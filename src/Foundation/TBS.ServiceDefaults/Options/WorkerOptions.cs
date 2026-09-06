using System.ComponentModel.DataAnnotations;

namespace TBS.ServiceDefaults.Options;

/// <summary>
/// Polling configuration shared by every background worker.
///
/// The legacy solution read these inline at each call site, for example
/// <c>configuration.GetValue("Worker:PollIntervalSeconds", 300)</c>, which put
/// the default in the code, a second default in appsettings.json, and no
/// validation anywhere. A typo in the configuration key silently fell back to
/// the inline default and the service looked healthy while polling on the
/// wrong interval.
///
/// Binding through this type with <c>ValidateOnStart</c> means a bad value
/// fails at startup with a named error instead of degrading quietly.
/// </summary>
public sealed class WorkerOptions
{
    /// <summary>Configuration section these options bind from.</summary>
    public const string SectionName = "Worker";

    /// <summary>
    /// Seconds to wait between cycles. Upper bound is a day: anything longer is
    /// almost certainly a units mistake (milliseconds entered as seconds).
    /// </summary>
    [Range(1, 86_400)]
    public int PollIntervalSeconds { get; init; } = 60;

    /// <summary>Rows or items requested per batch.</summary>
    [Range(1, 1_000_000)]
    public int BatchSize { get; init; } = 1_000;

    /// <summary>
    /// Maximum units of work processed concurrently, where a worker supports it
    /// (for example merchants in the feed ingester).
    /// </summary>
    [Range(1, 256)]
    public int MaxConcurrency { get; init; } = 4;

    /// <summary>
    /// Delay before the first cycle. Lets dependencies settle after a cold
    /// start so the first run does not fail purely on ordering.
    /// </summary>
    [Range(0, 3_600)]
    public int StartupDelaySeconds { get; init; }

    public TimeSpan PollInterval => TimeSpan.FromSeconds(PollIntervalSeconds);

    public TimeSpan StartupDelay => TimeSpan.FromSeconds(StartupDelaySeconds);
}
