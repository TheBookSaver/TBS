namespace TBS.DataModel.Messaging;

/// <summary>
/// Published to Redpanda topic 'tbs.price-updates' by TBS.Services.CorrelationSync.
/// Consumed by TBS.Services.ElasticSync to update Elasticsearch price data.
/// </summary>
public class PriceUpdateMessage
{
    public long     CoreProductId { get; set; }
    public string   MerchantId   { get; set; } = string.Empty;
    public decimal  Price        { get; set; }
    public string   Currency     { get; set; } = "GBP";
    public DateTime RecordedAt   { get; set; }
    public string   EventId      { get; set; } = Guid.NewGuid().ToString();
}
