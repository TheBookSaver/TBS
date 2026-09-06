using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TBS.ServiceDefaults.Options;

namespace TBS.Workers;

/// <summary>
/// Base class for the poll-process-sleep workers.
///
/// The legacy solution repeated this loop in six services with small,
/// unexplained variations. Two of them swallowed the shutdown cancellation and
/// two rethrew it; one logged on cancellation, which risked throwing during
/// shutdown because logging providers may already be disposed. None of them
/// backed off after a failure: every worker retried on the same fixed interval,
/// so a datastore outage produced a steady stream of identical failures for as
/// long as it lasted.
///
/// Derived classes implement <see cref="ExecuteCycleAsync"/> and nothing else.
/// See docs/audit-findings.md section 4.
/// </summary>
public abstract class PollingWorkerBase(
    IOptions<WorkerOptions> options,
    ILogger logger) : BackgroundService
{
    /// <summary>Cap on the backoff so a long outage cannot stall recovery.</summary>
    private static readonly TimeSpan MaxBackoff = TimeSpan.FromMinutes(5);

    protected WorkerOptions Options { get; } = options.Value;

    protected ILogger Logger { get; } = logger;

    /// <summary>Name used in log messages. Defaults to the concrete type name.</summary>
    protected virtual string WorkerName => GetType().Name;

    /// <summary>
    /// One unit of work. Exceptions are caught, logged and backed off by the
    /// base class, so implementations should not add their own retry loop.
    /// </summary>
    protected abstract Task ExecuteCycleAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Optional hook for one-time setup before the first cycle, such as
    /// ensuring an index exists.
    /// </summary>
    protected virtual Task InitialiseAsync(CancellationToken cancellationToken) =>
        Task.CompletedTask;

    protected sealed override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        Logger.LogInformation(
            "{Worker} starting. Poll interval {PollInterval}, batch size {BatchSize}.",
            WorkerName, Options.PollInterval, Options.BatchSize);

        if (Options.StartupDelay > TimeSpan.Zero &&
            !await DelayAsync(Options.StartupDelay, stoppingToken).ConfigureAwait(false))
        {
            return;
        }

        try
        {
            await InitialiseAsync(stoppingToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            // Initialisation failing is not fatal: the dependency may simply not
            // be up yet. Log and enter the normal loop, where backoff applies.
            Logger.LogError(ex, "{Worker} initialisation failed. Continuing into the poll loop.", WorkerName);
        }

        var consecutiveFailures = 0;

        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = Options.PollInterval;

            try
            {
                await ExecuteCycleAsync(stoppingToken).ConfigureAwait(false);

                if (consecutiveFailures > 0)
                {
                    Logger.LogInformation(
                        "{Worker} recovered after {Failures} consecutive failure(s).",
                        WorkerName, consecutiveFailures);
                    consecutiveFailures = 0;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Shutdown. Deliberately not logged: logging providers may
                // already be disposed, and a throw here would take the whole
                // BackgroundService down. The legacy CorrelationSync worked
                // around this with try/catch around each log call instead.
                break;
            }
            catch (Exception ex)
            {
                consecutiveFailures++;
                delay = BackoffFor(consecutiveFailures, Options.PollInterval);

                Logger.LogError(
                    ex,
                    "{Worker} cycle failed ({Failures} consecutive). Next attempt in {Delay}.",
                    WorkerName, consecutiveFailures, delay);
            }

            if (!await DelayAsync(delay, stoppingToken).ConfigureAwait(false))
            {
                break;
            }
        }

        Logger.LogInformation("{Worker} stopped.", WorkerName);
    }

    /// <summary>
    /// Exponential backoff, doubling per consecutive failure and capped at
    /// <see cref="MaxBackoff"/>. Never shorter than the configured interval, so
    /// a failing worker cannot poll harder than a healthy one.
    /// </summary>
    internal static TimeSpan BackoffFor(int consecutiveFailures, TimeSpan pollInterval)
    {
        if (consecutiveFailures <= 1)
        {
            return pollInterval;
        }

        // Shift rather than Math.Pow, and clamp the exponent, so a long outage
        // cannot overflow the multiplication.
        var exponent = Math.Min(consecutiveFailures - 1, 16);
        var multiplier = 1L << exponent;

        var ticks = pollInterval.Ticks;
        if (ticks > MaxBackoff.Ticks / multiplier)
        {
            return MaxBackoff;
        }

        var backoff = TimeSpan.FromTicks(ticks * multiplier);
        return backoff > MaxBackoff ? MaxBackoff : backoff;
    }

    /// <summary>
    /// Delays, returning false if shutdown was requested during the wait.
    /// Wrapping this keeps the OperationCanceledException handling in one place
    /// rather than repeated around every Task.Delay.
    /// </summary>
    private static async Task<bool> DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
