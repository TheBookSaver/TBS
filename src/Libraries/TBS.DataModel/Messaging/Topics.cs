namespace TBS.DataModel.Messaging;

/// <summary>Redpanda / Kafka topic name constants.</summary>
public static class Topics
{
    public const string PriceUpdates    = "tbs.price-updates";
    public const string ProductUpdates  = "tbs.product-updates";
    public const string FeedIngested    = "tbs.feed-ingested";
    public const string CorrelationDone = "tbs.correlation-done";
}