using System.Text.Json;
using Confluent.Kafka;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TBS.DataAccess.ClickHouse;
using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Messaging;
using TBS.DataModel.Models;
using TBS.ServiceDefaults.Options;
using TBS.Workers;

namespace TBS.Services.CorrelationSync;

/// <summary>
/// Syncs correlation decisions from PostgreSQL into ClickHouse A
/// product_core_mapping over two paths.
///
/// <para><b>Event-driven.</b> Consumes the correlation-done topic and writes the
/// mapping immediately. This is a latency optimisation.</para>
///
/// <para><b>Catch-up scan.</b> Periodically reads correlated listings from
/// PostgreSQL and upserts their mappings. This is the authoritative path: it
/// reconciles anything the event path missed, whether the event was never
/// published, never delivered, or failed to apply.</para>
///
/// That division matters for the failure handling below. The event path is
/// allowed to give up on a message precisely because the scan will find it.
/// </summary>
public sealed class Worker(
    IProductCoreMappingRepository mappingRepository,
    IMerchantProductListingRepository listingRepository,
    IWatermarkStore watermarks,
    IOptions<KafkaOptions> kafkaOptions,
    IOptions<WorkerOptions> options,
    ILogger<Worker> logger) : PollingWorkerBase(options, logger)
{
    internal const string CatchUpWatermarkKey = "TBS.Services.CorrelationSync.CatchUp";

    private readonly KafkaOptions kafka = kafkaOptions.Value;

    protected override string WorkerName => "CorrelationSync";

    /// <summary>
    /// The polling loop drives the catch-up scan. The consumer runs alongside it
    /// on its own long-lived task, started once.
    /// </summary>
    protected override Task InitialiseAsync(CancellationToken cancellationToken)
    {
        _ = Task.Run(() => RunConsumerAsync(cancellationToken), CancellationToken.None);
        return Task.CompletedTask;
    }

    protected override async Task ExecuteCycleAsync(CancellationToken cancellationToken)
    {
        var cursor = await watermarks.GetAsync(CatchUpWatermarkKey, cancellationToken);

        var correlated = await listingRepository.GetCorrelatedAfterAsync(
            cursor.Timestamp, Options.BatchSize, cancellationToken);

        if (correlated.Count == 0)
        {
            Logger.LogDebug("Catch-up scan found no new correlations since {Cursor}.", cursor);
            return;
        }

        var mappings = correlated.Select(l => new ProductCoreMapping
        {
            MerchantId = l.MerchantId,
            ExternalId = l.ExternalId,
            CoreProductId = l.CoreProductId!.Value,
            MappedAt = l.CorrelatedAt?.ToUniversalTime() ?? DateTime.UtcNow,
        }).ToList();

        await mappingRepository.InsertBatchAsync(mappings, cancellationToken);

        // Advance on the same column the query filtered by, folding through
        // Watermark.Advance so the cursor cannot move backwards.
        //
        // The legacy version computed Max(CorrelatedAt) and then subtracted five
        // seconds, deliberately replaying a window because the table it wrote to
        // had nowhere to store a tie-breaker and it had no other way to avoid
        // losing rows that shared a timestamp across a batch boundary. The
        // watermark store now carries an id component, so the overlap hack is
        // no longer needed.
        var next = correlated.Aggregate(cursor, (c, l) =>
            c.Advance(l.CorrelatedAt?.ToUniversalTime() ?? DateTime.UtcNow, l.Id));

        await watermarks.SetAsync(CatchUpWatermarkKey, next, cancellationToken);

        Logger.LogInformation(
            "Catch-up scan synced {Count} correlations to ClickHouse A, cursor -> {Cursor}.",
            mappings.Count, next);
    }

    private async Task RunConsumerAsync(CancellationToken ct)
    {
        var config = new ConsumerConfig
        {
            BootstrapServers = kafka.BootstrapServers,
            GroupId = kafka.ConsumerGroupId ?? "tbs-correlation-sync",
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false,
            SocketKeepaliveEnable = true,
            ReconnectBackoffMaxMs = 5_000,
            SessionTimeoutMs = kafka.SessionTimeoutMs,
        };

        // Redpanda 24.1.x has a known issue with incremental fetch sessions
        // (FETCH_SESSION_NOACK) that causes immediate disconnects with
        // librdkafka. Disabling them forces full fetches and avoids it.
        config.Set("fetch.max.bytes", "1048576");
        config.Set("enable.incremental.fetch.sessions", "false");

        using var consumer = new ConsumerBuilder<string, string>(config)
            .SetErrorHandler((_, e) => SafeLog(ct, () =>
                Logger.LogError("Kafka consumer error: {Reason} (code={Code}, fatal={Fatal})",
                    e.Reason, e.Code, e.IsFatal)))
            .SetLogHandler((_, m) => SafeLog(ct, () =>
                Logger.Log(MapLevel(m.Level), "[rdkafka] {Message}", m.Message)))
            .Build();

        consumer.Subscribe(Topics.CorrelationDone);
        Logger.LogInformation("Subscribed to '{Topic}'.", Topics.CorrelationDone);

        try
        {
            while (!ct.IsCancellationRequested)
            {
                ConsumeResult<string, string>? result;

                try
                {
                    // Consume blocks, so it is offloaded rather than starving
                    // the async scheduler for the poll timeout.
                    result = await Task.Run(() => consumer.Consume(TimeSpan.FromSeconds(3)), ct);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                if (result is null)
                {
                    continue;
                }

                await HandleWithRetryAsync(consumer, result, ct);
            }
        }
        finally
        {
            consumer.Close();
        }
    }

    /// <summary>
    /// Handles one message, retrying transient failures, and always commits.
    ///
    /// This is the fix for audit finding 2.3. The legacy handler caught the
    /// exception, logged "offset not committed", and continued to the next
    /// message. Kafka offsets are cumulative, so the next successful commit
    /// committed the failed message's offset too. The message was dropped and
    /// the log said the opposite, which is worse than either outcome on its own.
    ///
    /// The behaviour is now explicit: retry with backoff, and if the message
    /// still cannot be handled, log at Error stating plainly that it is being
    /// skipped and that the catch-up scan will reconcile it, then commit.
    ///
    /// Committing after exhausting retries is deliberate rather than
    /// convenient. Blocking on a poison message would stall the whole partition
    /// and stop every later correlation from syncing, to protect a record that
    /// the catch-up scan re-derives from PostgreSQL within one interval anyway.
    /// A dead-letter topic was considered and rejected for the same reason: it
    /// would add a queue nobody reads to hold data that is already durable
    /// upstream.
    /// </summary>
    private async Task HandleWithRetryAsync(
        IConsumer<string, string> consumer,
        ConsumeResult<string, string> result,
        CancellationToken ct)
    {
        for (var attempt = 1; attempt <= kafka.MaxHandlerAttempts; attempt++)
        {
            try
            {
                await HandleEventAsync(result.Message.Value, ct);
                consumer.Commit(result);
                return;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                // Shutdown: do not commit, do not retry. The message is
                // redelivered on restart, which is correct.
                return;
            }
            catch (Exception ex) when (attempt < kafka.MaxHandlerAttempts)
            {
                var delay = TimeSpan.FromMilliseconds(kafka.HandlerRetryBaseDelayMs * Math.Pow(2, attempt - 1));

                Logger.LogWarning(ex,
                    "Failed to handle CorrelationDoneMessage (key={Key}), attempt {Attempt}/{Max}. Retrying in {Delay}.",
                    result.Message.Key, attempt, kafka.MaxHandlerAttempts, delay);

                try
                {
                    await Task.Delay(delay, ct);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
            catch (Exception ex)
            {
                Logger.LogError(ex,
                    "Failed to handle CorrelationDoneMessage (key={Key}) after {Attempts} attempts. " +
                    "Skipping it and committing the offset; the catch-up scan will reconcile this mapping from PostgreSQL.",
                    result.Message.Key, kafka.MaxHandlerAttempts);

                consumer.Commit(result);
                return;
            }
        }
    }

    private async Task HandleEventAsync(string json, CancellationToken ct)
    {
        CorrelationDoneMessage? message;

        try
        {
            message = JsonSerializer.Deserialize<CorrelationDoneMessage>(json);
        }
        catch (JsonException ex)
        {
            // Malformed payload is not transient: retrying cannot help, and the
            // catch-up scan covers the record. Swallow rather than burn retries.
            Logger.LogWarning(ex, "Discarding unparseable CorrelationDoneMessage: {Json}", json);
            return;
        }

        if (message is null)
        {
            return;
        }

        await mappingRepository.InsertBatchAsync(
            [
                new ProductCoreMapping
                {
                    MerchantId = message.MerchantId,
                    ExternalId = message.ExternalId,
                    CoreProductId = message.CoreProductId,
                    MappedAt = message.CorrelatedAt,
                }
            ],
            ct);

        Logger.LogDebug(
            "Event sync: merchant={MerchantId} external={ExternalId} -> core={CoreProductId}",
            message.MerchantId, message.ExternalId, message.CoreProductId);
    }

    /// <summary>
    /// librdkafka invokes its callbacks on its own threads, including during
    /// shutdown when logging providers may already be disposed. A throw there
    /// would take the whole BackgroundService down.
    /// </summary>
    private static void SafeLog(CancellationToken ct, Action log)
    {
        if (ct.IsCancellationRequested)
        {
            return;
        }

        try
        {
            log();
        }
        catch
        {
            // Logging provider disposed during shutdown.
        }
    }

    private static LogLevel MapLevel(SyslogLevel level) => level switch
    {
        SyslogLevel.Emergency or SyslogLevel.Alert or SyslogLevel.Critical => LogLevel.Critical,
        SyslogLevel.Error => LogLevel.Error,
        SyslogLevel.Warning => LogLevel.Warning,
        SyslogLevel.Notice => LogLevel.Information,
        SyslogLevel.Info => LogLevel.Debug,
        _ => LogLevel.Trace,
    };
}
