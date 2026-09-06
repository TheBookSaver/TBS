using System.Text.Json;
using Confluent.Kafka;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Messaging;
using TBS.DataModel.Models;
using TBS.DataModel.Models.Product;
using TBS.DataModel.Settings;
using TBS.ServiceDefaults.Options;
using TBS.Workers;

namespace TBS.Services.Correlation;

/// <summary>
/// Batch correlation pipeline:
/// <list type="number">
///   <item>Fetch pending listings.</item>
///   <item>Pre-deduplicate within the batch by valid GTIN, so one representative
///   stands in for every listing sharing a barcode.</item>
///   <item>Run the enabled algorithms in execution order, on representatives only.</item>
///   <item>Propagate each representative's decision to its group members.</item>
///   <item>Execute decisions, then publish correlation-done events.</item>
/// </list>
/// </summary>
public sealed class Worker(
    IMerchantProductListingRepository listingRepository,
    ICoreProductRepository coreProductRepository,
    ICorrelationAlgorithmRepository algorithmRepository,
    ICorrelationSettingsResolver correlationSettingsResolver,
    IEnumerable<ICorrelationAlgorithm> algorithms,
    IOptions<KafkaOptions> kafkaOptions,
    IOptions<WorkerOptions> options,
    ILogger<Worker> logger) : PollingWorkerBase(options, logger), IDisposable
{
    private readonly KafkaOptions kafka = kafkaOptions.Value;
    private IProducer<string, string>? producer;

    protected override string WorkerName => "Correlation";

    protected override Task InitialiseAsync(CancellationToken cancellationToken)
    {
        // Built once and reused across cycles. The legacy worker created the
        // producer inside ExecuteAsync, which was equivalent but tied its
        // lifetime to the loop body.
        producer = new ProducerBuilder<string, string>(new ProducerConfig
        {
            BootstrapServers = kafka.BootstrapServers,
            MessageTimeoutMs = kafka.MessageTimeoutMs,
            // Batching matters here: a single cycle can publish thousands of
            // correlation-done events, and without linger each would be its own
            // round-trip.
            LingerMs = kafka.LingerMs,
            QueueBufferingMaxMessages = kafka.QueueBufferingMaxMessages,
            BatchSize = 1_000_000,
        }).Build();

        return Task.CompletedTask;
    }

    protected override async Task ExecuteCycleAsync(CancellationToken cancellationToken)
    {
        var pending = await listingRepository.GetByCorrelationStatusAsync(
            CorrelationStatus.Pending, Options.BatchSize, cancellationToken);

        if (pending.Count == 0)
        {
            return;
        }

        Logger.LogInformation("Correlation cycle: processing {Count} pending listings.", pending.Count);

        var thresholds = await correlationSettingsResolver.ResolveAsync(0, null, cancellationToken);
        var algorithmSettings = await algorithmRepository.GetEnabledAsync(cancellationToken);
        var algorithmMap = algorithms.ToDictionary(a => a.Name);

        var (representatives, groups) = PreDeduplicate(pending);

        Logger.LogDebug(
            "Batch pre-dedup: {Total} listings to {Reps} representatives ({Dupes} within-batch duplicates).",
            pending.Count, representatives.Count, pending.Count - representatives.Count);

        var decisions = await RunAlgorithmsAsync(
            representatives, algorithmSettings, algorithmMap, thresholds, cancellationToken);

        PropagateToGroupMembers(groups, decisions);

        await ExecuteDecisionsAsync(pending, decisions, cancellationToken);
    }

    private async Task<Dictionary<long, CorrelationDecision>> RunAlgorithmsAsync(
        List<MerchantProductListing> representatives,
        IReadOnlyList<CorrelationAlgorithmSettings> algorithmSettings,
        Dictionary<string, ICorrelationAlgorithm> algorithmMap,
        CorrelationSettings thresholds,
        CancellationToken ct)
    {
        var decisions = new Dictionary<long, CorrelationDecision>();
        var unresolved = representatives.ToList();

        foreach (var settings in algorithmSettings)
        {
            if (unresolved.Count == 0)
            {
                break;
            }

            if (!algorithmMap.TryGetValue(settings.Name, out var algorithm))
            {
                continue;
            }

            var results = await algorithm.DecideBatchAsync(unresolved, settings, thresholds, ct);

            // The interface does not express this, but the call site depends on
            // it absolutely: results must be positionally aligned with the input.
            // Both shipped algorithms honour it, one by appending in order and
            // one by writing into a pre-sized array by index. A third that did
            // not would silently attach decisions to the wrong listings, which
            // is close to undetectable in production. Assert rather than trust.
            // See docs/audit-findings.md section 3.4.
            if (results.Count != unresolved.Count)
            {
                throw new InvalidOperationException(
                    $"Correlation algorithm '{algorithm.Name}' returned {results.Count} decisions " +
                    $"for {unresolved.Count} listings. Implementations must return exactly one " +
                    $"decision per input listing, in input order.");
            }

            var stillUnresolved = new List<MerchantProductListing>();

            for (var i = 0; i < unresolved.Count; i++)
            {
                var listing = unresolved[i];
                var decision = results[i];

                if (decision.ListingId != listing.Id)
                {
                    throw new InvalidOperationException(
                        $"Correlation algorithm '{algorithm.Name}' returned a decision for listing " +
                        $"{decision.ListingId} at position {i}, where listing {listing.Id} was expected. " +
                        $"Implementations must return decisions in input order.");
                }

                if (decision.Type is null)
                {
                    stillUnresolved.Add(listing);
                }
                else
                {
                    decisions[listing.Id] = decision;
                }
            }

            unresolved = stillUnresolved;
        }

        // Anything no algorithm could decide becomes a new CoreProduct.
        foreach (var listing in unresolved)
        {
            decisions[listing.Id] = new CorrelationDecision(
                listing.Id, CorrelationDecisionType.CreateNew, null, 0.0, "Fallback");
        }

        return decisions;
    }

    /// <summary>
    /// Copies each group representative's decision onto its members.
    ///
    /// For AutoCorrelate this shares the resolved CoreProductId directly. For
    /// CreateNew each member still inserts independently, which is safe because
    /// core_products has a partial unique index on non-empty barcode and
    /// InsertAsync falls back to the existing row on conflict, so a GTIN group
    /// converges on one product rather than creating one each.
    /// </summary>
    private static void PropagateToGroupMembers(
        Dictionary<string, List<MerchantProductListing>> groups,
        Dictionary<long, CorrelationDecision> decisions)
    {
        foreach (var group in groups.Values)
        {
            var representative = group[0];

            if (!decisions.TryGetValue(representative.Id, out var decision))
            {
                continue;
            }

            foreach (var member in group.Skip(1))
            {
                decisions[member.Id] = decision with { ListingId = member.Id };
            }
        }
    }

    private async Task ExecuteDecisionsAsync(
        IReadOnlyList<MerchantProductListing> pending,
        Dictionary<long, CorrelationDecision> decisions,
        CancellationToken ct)
    {
        int autoCorrelated = 0, created = 0, queued = 0, failed = 0;

        foreach (var listing in pending)
        {
            ct.ThrowIfCancellationRequested();

            if (!decisions.TryGetValue(listing.Id, out var decision))
            {
                continue;
            }

            try
            {
                switch (decision.Type)
                {
                    case CorrelationDecisionType.AutoCorrelate:
                        await listingRepository.SetCorrelationAsync(
                            listing.Id, CorrelationStatus.AutoCorrelated, decision.CoreProductId, ct);
                        Publish(listing, decision.CoreProductId!.Value);
                        autoCorrelated++;
                        break;

                    case CorrelationDecisionType.CreateNew:
                        var newId = await coreProductRepository.InsertAsync(new CoreProduct
                        {
                            Name = listing.Title,
                            Barcode = listing.Gtin ?? string.Empty,
                            Brand = listing.Brand ?? string.Empty,
                            Category = listing.GoogleProductCategory ?? string.Empty,
                            ProductType = listing.ProductType ?? string.Empty,
                            IsActive = true,
                        }, ct);

                        await listingRepository.SetCorrelationAsync(
                            listing.Id, CorrelationStatus.AutoCorrelated, newId, ct);
                        Publish(listing, newId);
                        created++;
                        break;

                    case CorrelationDecisionType.Queue:
                        await listingRepository.SetCorrelationAsync(
                            listing.Id, CorrelationStatus.Queued, decision.CoreProductId, ct);
                        queued++;
                        break;
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                failed++;
                Logger.LogError(ex, "Listing {Id}: decision execution failed.", listing.Id);
            }
        }

        // Flush before logging the summary so delivery callbacks have fired and
        // the counts reported are the counts actually delivered.
        producer?.Flush(TimeSpan.FromSeconds(60));

        Logger.LogInformation(
            "Correlation cycle complete: {Auto} auto-correlated, {Created} new CoreProducts, {Queued} queued, {Failed} failed.",
            autoCorrelated, created, queued, failed);
    }

    /// <summary>
    /// Groups listings by valid GTIN. Listings without one are their own group,
    /// keyed by merchant and external id, because nothing links them to anything
    /// else in the batch.
    /// </summary>
    private static (List<MerchantProductListing> Representatives, Dictionary<string, List<MerchantProductListing>> Groups)
        PreDeduplicate(IReadOnlyList<MerchantProductListing> listings)
    {
        var groups = new Dictionary<string, List<MerchantProductListing>>();
        var representatives = new List<MerchantProductListing>();

        foreach (var listing in listings)
        {
            var hasValidGtin =
                !string.IsNullOrWhiteSpace(listing.Gtin) &&
                (TBS.Common.BarcodeUtils.Barcode13.IsValid(listing.Gtin) ||
                 TBS.Common.BarcodeUtils.Barcode10.IsValid(listing.Gtin));

            var key = hasValidGtin
                ? $"gtin:{listing.Gtin}"
                : $"id:{listing.MerchantId}:{listing.ExternalId}";

            if (!groups.TryGetValue(key, out var group))
            {
                group = [];
                groups[key] = group;
                representatives.Add(listing);
            }

            group.Add(listing);
        }

        return (representatives, groups);
    }

    /// <summary>
    /// Fire-and-forget publish. Delivery failures arrive on the callback rather
    /// than as exceptions, and are recoverable: CorrelationSync's catch-up scan
    /// reconciles from PostgreSQL regardless of what reached the topic.
    /// </summary>
    private void Publish(MerchantProductListing listing, int coreProductId)
    {
        if (producer is null)
        {
            return;
        }

        // Captured as locals so the delivery callback does not read through the
        // listing reference after the enclosing loop has moved on.
        var merchantId = listing.MerchantId;
        var externalId = listing.ExternalId;

        var payload = JsonSerializer.Serialize(new CorrelationDoneMessage
        {
            MerchantId = merchantId,
            ExternalId = externalId,
            CoreProductId = coreProductId,
            CorrelatedAt = DateTime.UtcNow,
        });

        producer.Produce(
            Topics.CorrelationDone,
            new Message<string, string> { Key = $"{merchantId}:{externalId}", Value = payload },
            report =>
            {
                if (report.Error.IsError)
                {
                    Logger.LogWarning(
                        "CorrelationDoneMessage delivery failed for merchant={MerchantId} external={ExternalId}: {Reason}. The catch-up scan will recover it.",
                        merchantId, externalId, report.Error.Reason);
                }
            });
    }

    public override void Dispose()
    {
        producer?.Dispose();
        producer = null;
        base.Dispose();
        GC.SuppressFinalize(this);
    }
}
