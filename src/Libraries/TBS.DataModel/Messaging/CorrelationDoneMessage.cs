namespace TBS.DataModel.Messaging;

/// <summary>
/// Published to Redpanda topic 'tbs.correlation-done' by TBS.Services.Correlation whenever a
/// MerchantProductListing is correlated (auto or operator-approved) or re-correlated to a
/// different CoreProduct. Consumed by TBS.Services.CorrelationSync to fill/update core_product_id in
/// ClickHouse B product_core_mapping without using ClickHouse mutations.
/// </summary>
public class CorrelationDoneMessage
{
    public int      MerchantId      { get; set; }
    public string   ExternalId      { get; set; } = string.Empty;
    public int      CoreProductId   { get; set; }
    public DateTime CorrelatedAt    { get; set; }
    public string   EventId         { get; set; } = Guid.NewGuid().ToString();
}
