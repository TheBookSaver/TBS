namespace TBS.DataModel.Messaging;

/// <summary>Redpanda / Kafka topic name constants.</summary>
public static class Topics
{
    public const string PriceUpdates   = "bh.price-updates";
    public const string ProductUpdates = "bh.product-updates";
    public const string FeedIngested   = "bh.feed-ingested";
    public const string CorrelationDone = "bh.correlation-done";
}