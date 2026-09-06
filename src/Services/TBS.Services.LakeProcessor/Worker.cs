using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TBS.DataAccess.ClickHouse;
using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Models;
using TBS.DataModel.Models.Merchant;
using TBS.DataModel.Models.Product;
using TBS.ServiceDefaults.Options;
using TBS.Workers;

namespace TBS.Services.LakeProcessor;

/// <summary>
/// Evaluates raw ClickHouse A products against the promotion rules and promotes
/// the survivors into PostgreSQL merchant_product_listings.
///
/// This is a full re-evaluation each cycle rather than an incremental scan,
/// deliberately: promotion rules are operator-editable data, so a rule change
/// must be able to promote a product that was previously rejected, and no
/// watermark over the product table would ever revisit it.
///
/// The legacy version read each merchant's catalogue with a hard 50,000-row
/// cap and no pagination, so a merchant with more products than that had the
/// remainder silently ignored on every cycle. It now streams the full
/// catalogue in keyset-paged batches. See docs/audit-findings.md section 2.4.
/// </summary>
public sealed class Worker(
    IMerchantRepository merchantRepository,
    IMerchantProductRepository clickHouseProducts,
    IMerchantFeedRepository merchantFeedRepository,
    IMerchantProductListingRepository listingRepository,
    IPromotionRuleResolver promotionRuleResolver,
    FilterPipeline filterPipeline,
    IOptions<WorkerOptions> options,
    ILogger<Worker> logger) : PollingWorkerBase(options, logger)
{
    protected override string WorkerName => "LakeProcessor";

    protected override async Task ExecuteCycleAsync(CancellationToken cancellationToken)
    {
        var merchants = await merchantRepository.GetActiveAsync(cancellationToken);

        Logger.LogInformation("Starting promotion cycle for {Count} active merchants.", merchants.Count);

        foreach (var merchant in merchants)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                await PromoteMerchantAsync(merchant, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // One merchant's failure must not block the others. Note this
                // deliberately does not rethrow, so the cycle is reported as
                // successful and the base class does not back off: a single bad
                // merchant is not a reason to slow the whole pipeline down.
                Logger.LogError(ex, "Merchant {MerchantId} ({MerchantName}): promotion failed.",
                    merchant.Id, merchant.Name);
            }
        }
    }

    private async Task PromoteMerchantAsync(Merchant merchant, CancellationToken ct)
    {
        var feeds = await merchantFeedRepository.GetByMerchantIdAsync(merchant.Id, ct);
        var activeFeed = feeds.FirstOrDefault(f => f.IsActive);
        var rules = await promotionRuleResolver.ResolveAsync(merchant.Id, activeFeed?.Id, ct);

        var totalSeen = 0;
        var totalPromoted = 0;
        var totalRejected = 0;

        // Streamed in batches rather than materialising the whole catalogue.
        // Each batch is promoted in its own transaction, so a failure part-way
        // through a large merchant leaves earlier batches durably promoted
        // rather than rolling back an hour of work.
        await foreach (var batch in clickHouseProducts.StreamByMerchantAsync(merchant.Id, Options.BatchSize, ct))
        {
            var statuses = await listingRepository.GetCorrelationStatusesAsync(
                merchant.Id, batch.Select(p => p.ExternalId).ToList(), ct);

            var toPromote = new List<MerchantProductListing>(batch.Count);

            foreach (var product in batch)
            {
                var isAlreadyCoreProduct =
                    statuses.TryGetValue(product.ExternalId, out var status) &&
                    status is CorrelationStatus.AutoCorrelated or CorrelationStatus.ApprovedByOperator;

                var result = filterPipeline.Evaluate(product, isAlreadyCoreProduct, rules);

                if (result.IsSuccess)
                {
                    toPromote.Add(MerchantProductListingMapper.ToListing(result.Value!, merchant.Name));
                }
                else
                {
                    totalRejected++;
                    Logger.LogDebug(
                        "Merchant {MerchantId}: product {ExternalId} rejected by filter: {Reason}",
                        merchant.Id, product.ExternalId, result.Error);
                }
            }

            if (toPromote.Count > 0)
            {
                await listingRepository.PromoteBatchAsync(toPromote, ct);
                totalPromoted += toPromote.Count;
            }

            totalSeen += batch.Count;
        }

        if (totalSeen > 0)
        {
            Logger.LogInformation(
                "Merchant {MerchantId} ({MerchantName}): promoted {Promoted}/{Total} products ({Rejected} rejected by filter).",
                merchant.Id, merchant.Name, totalPromoted, totalSeen, totalRejected);
        }
    }
}
