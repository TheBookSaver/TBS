using System.ComponentModel.DataAnnotations;

namespace TBS.ServiceDefaults.Options;

/// <summary>
/// Redpanda / Kafka connection settings.
///
/// Deliberately free of any Confluent.Kafka types so that services which only
/// need the address do not take a dependency on the client library, and so this
/// can be validated at startup like every other option. Services map it onto a
/// ProducerConfig or ConsumerConfig themselves.
///
/// The legacy services built ProducerConfig and ConsumerConfig inline with
/// hardcoded literals for timeouts, batch sizes and the consumer group id, so
/// tuning any of them meant a code change and the two services' settings could
/// drift apart unnoticed.
/// </summary>
public sealed class KafkaOptions
{
    public const string SectionName = "Redpanda";

    [Required(AllowEmptyStrings = false)]
    public string BootstrapServers { get; init; } = string.Empty;

    public string? SchemaRegistryUrl { get; init; }

    /// <summary>
    /// Consumer group. Only meaningful for consuming services; leaving it unset
    /// on a producer is fine.
    /// </summary>
    public string? ConsumerGroupId { get; init; }

    [Range(1_000, 600_000)]
    public int MessageTimeoutMs { get; init; } = 60_000;

    /// <summary>
    /// How long the producer waits to fill a batch before sending. Small values
    /// cost round-trips; large values cost latency. 50ms is the legacy value and
    /// matters because a correlation cycle can publish thousands of events.
    /// </summary>
    [Range(0, 30_000)]
    public int LingerMs { get; init; } = 50;

    [Range(1_000, 300_000)]
    public int SessionTimeoutMs { get; init; } = 30_000;

    [Range(1, 1_000_000)]
    public int QueueBufferingMaxMessages { get; init; } = 100_000;

    /// <summary>
    /// Attempts made to handle a single consumed message before giving up on it.
    /// </summary>
    [Range(1, 20)]
    public int MaxHandlerAttempts { get; init; } = 3;

    /// <summary>
    /// Base delay between handler attempts; doubles per attempt.
    /// </summary>
    [Range(10, 60_000)]
    public int HandlerRetryBaseDelayMs { get; init; } = 250;
}
