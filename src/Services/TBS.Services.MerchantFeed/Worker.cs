using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TBS.DataAccess.ClickHouse;
using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Models.Merchant;
using TBS.DataModel.Models.Product;
using TBS.FeedEngine;
using TBS.ServiceDefaults.Options;
using TBS.Workers;

namespace TBS.Services.MerchantFeed;

/// <summary>
/// Fetches and parses each active merchant's feed, bulk-inserting the results
/// into ClickHouse A merchant_products.
///
/// Merchants are processed concurrently up to
/// <see cref="WorkerOptions.MaxConcurrency"/>, because a cycle's wall-clock
/// time is dominated by waiting on remote feed endpoints rather than by local
/// work.
/// </summary>
public sealed class Worker(
    IMerchantRepository merchantRepository,
    IMerchantFeedRepository merchantFeedRepository,
    IMerchantProductRepository merchantProductRepository,
    FeedEngineRegistry feedEngineRegistry,
    IOptions<WorkerOptions> options,
    ILogger<Worker> logger) : PollingWorkerBase(options, logger)
{
    protected override string WorkerName => "MerchantFeed";

    protected override async Task ExecuteCycleAsync(CancellationToken cancellationToken)
    {
        var merchants = await merchantRepository.GetActiveAsync(cancellationToken);

        Logger.LogInformation(
            "Starting feed ingestion cycle for {Count} active merchants (max {Concurrency} concurrent).",
            merchants.Count, Options.MaxConcurrency);

        await Parallel.ForEachAsync(
            merchants,
            new ParallelOptions
            {
                MaxDegreeOfParallelism = Options.MaxConcurrency,
                CancellationToken = cancellationToken,
            },
            IngestMerchantAsync);
    }

    private async ValueTask IngestMerchantAsync(Merchant merchant, CancellationToken ct)
    {
        try
        {
            var feeds = await merchantFeedRepository.GetByMerchantIdAsync(merchant.Id, ct);
            var feed = feeds.FirstOrDefault(f => f.IsActive);

            if (feed is null)
            {
                Logger.LogWarning(
                    "Merchant {MerchantId} ({MerchantName}): no active feed configured, skipping.",
                    merchant.Id, merchant.Name);
                return;
            }

            var provider = feedEngineRegistry.Resolve(feed.ProviderType);

            // Flushed in batches rather than accumulating the whole feed.
            //
            // The legacy worker built one List<MerchantProduct> for an entire
            // merchant catalogue and inserted it in a single call at the end,
            // so memory scaled with the largest feed and a crash part-way
            // through discarded everything parsed so far. Batching bounds both.
            var buffer = new List<MerchantProduct>(Options.BatchSize);
            var ingested = 0;
            var failures = 0;

            await foreach (var result in provider.FetchAndParseAsync(merchant, ct))
            {
                if (result.IsSuccess)
                {
                    buffer.Add(result.Value!);

                    if (buffer.Count >= Options.BatchSize)
                    {
                        await merchantProductRepository.InsertBatchAsync(buffer, ct);
                        ingested += buffer.Count;
                        buffer.Clear();
                    }
                }
                else
                {
                    failures++;
                    Logger.LogWarning(
                        "Merchant {MerchantId} ({MerchantName}): feed item failed: {Error}",
                        merchant.Id, merchant.Name, result.Error);
                }
            }

            if (buffer.Count > 0)
            {
                await merchantProductRepository.InsertBatchAsync(buffer, ct);
                ingested += buffer.Count;
            }

            Logger.LogInformation(
                "Merchant {MerchantId} ({MerchantName}): ingested {Ingested} products, {Failures} failures.",
                merchant.Id, merchant.Name, ingested, failures);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // One merchant's provider or parser failing must not affect the
            // others. Not rethrown, so the cycle is still reported as
            // successful and the base class does not back off the whole
            // pipeline because of a single bad feed.
            Logger.LogError(ex, "Merchant {MerchantId} ({MerchantName}): feed ingestion failed.",
                merchant.Id, merchant.Name);
        }
    }
}
