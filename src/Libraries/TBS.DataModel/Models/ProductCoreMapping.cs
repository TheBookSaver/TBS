namespace TBS.DataModel.Models;

/// <summary>
/// Maps a (merchant_id, external_id) pair to a core_product_id in ClickHouse B
/// The Book Saver_rt.product_core_mapping. Written by TBS.Services.CorrelationSync on receiving a
/// CorrelationDoneMessage from Redpanda, or during its hourly catch-up scan.
/// Operator corrections produce a new insert with a newer mapped_at, which
/// ReplacingMergeTree(mapped_at) will keep during background merges.
/// </summary>
public class ProductCoreMapping
{
    public int      MerchantId     { get; set; }
    public string   ExternalId     { get; set; } = string.Empty;
    public long     CoreProductId  { get; set; }
    public DateTime MappedAt       { get; set; }
}
