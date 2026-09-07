using System.Threading.Channels;
using TBS.DataAccess.ClickHouse;
using TBS.DataModel.Models;
using TBS.Web.DataAccess;
using TBS.Web.DataAccess.Models;

namespace TBS.Web.Api.Services;

/// <summary>A click awaiting persistence.</summary>
public sealed record PendingClick(
    Guid ClickId,
    string ClickToken,
    int ProductId,
    int MerchantId,
    string ExternalId,
    decimal Price,
    string Currency,
    Guid? UserId,
    byte[]? IpHash,
    string? SaltEpoch,
    string? CountryCode,
    string? SessionId,
    string? UserAgent,
    string? Referrer);

/// <summary>
/// Buffers affiliate clicks and writes them off the request path.
///
/// The redirect must never wait on a database. A user who clicks "buy" and sits
/// on a spinner because ClickHouse is slow is lost revenue, and revenue is the
/// entire point of this endpoint.
///
/// A bounded channel drained by a background service is used rather than
/// fire-and-forget Task.Run for two reasons. First, a task started on the
/// request path captures scoped services that are disposed as soon as the
/// response completes, so the write can fail with ObjectDisposedException
/// precisely under the load that makes it slow. Second, an unbounded spawn of
/// tasks has no backpressure: a ClickHouse stall would grow work items until
/// the process runs out of memory. The bounded channel drops instead, which is
/// the correct trade — a lost analytics row is cheaper than an unavailable site.
/// </summary>
public sealed class ClickTrackingQueue(ILogger<ClickTrackingQueue> logger)
{
    // Sized to absorb a burst without becoming a second, invisible memory leak.
    private const int Capacity = 10_000;

    private readonly Channel<PendingClick> _channel =
        Channel.CreateBounded<PendingClick>(new BoundedChannelOptions(Capacity)
        {
            // Drop the newest rather than block the writer. Blocking would push
            // the latency we are trying to avoid straight back onto the request.
            FullMode = BoundedChannelFullMode.DropWrite,
            SingleReader = true,
            SingleWriter = false,
        });

    public ChannelReader<PendingClick> Reader => _channel.Reader;

    public void Enqueue(PendingClick click)
    {
        if (!_channel.Writer.TryWrite(click))
        {
            logger.LogWarning(
                "Click tracking queue full; dropped click {ClickId}. The redirect still succeeded.",
                click.ClickId);
        }
    }
}

/// <summary>
/// Drains <see cref="ClickTrackingQueue"/> into both stores.
///
/// Each click is written twice, on purpose. ClickHouse is the analytics copy:
/// cheap to aggregate, but it accepts inserts at-least-once and enforces no
/// uniqueness, so duplicates are possible. PostgreSQL holds the deduplicated
/// financial record used to reconcile commission. The two failures are handled
/// independently so that losing analytics never costs a payout record.
/// </summary>
public sealed class ClickTrackingWriter(
    ClickTrackingQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<ClickTrackingWriter> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var click in queue.Reader.ReadAllAsync(stoppingToken))
        {
            // A fresh scope per item: this service is a singleton and the
            // repositories are scoped, so resolving them here rather than
            // capturing them is what keeps the write valid long after the
            // originating request has ended.
            using var scope = scopeFactory.CreateScope();

            await WriteReconciliationRecordAsync(scope.ServiceProvider, click, stoppingToken);
            await WriteAnalyticsRecordAsync(scope.ServiceProvider, click, stoppingToken);
        }
    }

    /// <summary>Durable, deduplicated record. Written first — it is the one that pays.</summary>
    private async Task WriteReconciliationRecordAsync(
        IServiceProvider services, PendingClick click, CancellationToken ct)
    {
        try
        {
            var repository = services.GetRequiredService<IAffiliateClickRepository>();

            await repository.RecordAsync(new AffiliateClick
            {
                ClickId = click.ClickId,
                UserId = click.UserId,
                ProductId = click.ProductId,
                MerchantId = click.MerchantId,
                OfferPrice = click.Price,
                OfferCurrency = click.Currency,
                IpHash = click.IpHash,
                SaltEpoch = click.SaltEpoch,
                CountryCode = click.CountryCode,
            }, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "Failed to persist reconciliation record for click {ClickId}. "
                + "This click may not be reconcilable against network reports.",
                click.ClickId);
        }
    }

    private async Task WriteAnalyticsRecordAsync(
        IServiceProvider services, PendingClick click, CancellationToken ct)
    {
        try
        {
            var repository = services.GetRequiredService<IClickEventRepository>();

            await repository.InsertAsync(new ClickEvent
            {
                ClickId = click.ClickToken,
                CoreProductId = click.ProductId,
                MerchantId = click.MerchantId,
                ExternalId = click.ExternalId,
                PriceShown = click.Price,
                Currency = click.Currency,
                ClickedAt = DateTime.UtcNow,
                // Populated only where consent allows; see OutController.
                SessionId = click.SessionId ?? string.Empty,
                UserAgent = click.UserAgent ?? string.Empty,
                Referrer = click.Referrer ?? string.Empty,
                IpHash = click.IpHash is null ? string.Empty : Convert.ToHexString(click.IpHash),
            }, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to write analytics record for click {ClickId}.", click.ClickId);
        }
    }
}
