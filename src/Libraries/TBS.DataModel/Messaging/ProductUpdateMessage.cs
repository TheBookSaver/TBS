namespace TBS.DataModel.Messaging;

/// <summary>
/// Published to Redpanda topic 'tbs.product-updates' when a CoreProduct is created/updated in PostgreSQL.
/// Consumed by TBS.Services.ElasticSync to update Elasticsearch product catalog.
/// </summary>
public class ProductUpdateMessage
{
    public long     CoreProductId { get; set; }
    /// <summary>Created | Updated | Deactivated</summary>
    public string   ChangeType    { get; set; } = "Updated";
    public DateTime ChangedAt     { get; set; }
    public string   EventId       { get; set; } = Guid.NewGuid().ToString();
}