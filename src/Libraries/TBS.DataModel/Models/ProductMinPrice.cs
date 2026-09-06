namespace TBS.DataModel.Models;

/// <summary>
/// The cheapest current offer for a CoreProduct, aggregated across all merchants in
/// ClickHouse B.
///
/// Produced by the price sync path in TBS.Services.ElasticSync, which projects this onto the
/// Elasticsearch book document as sort/filter metadata. It is not the authoritative
/// price â€” the product detail page reads live offers straight from ClickHouse B.
/// </summary>
public class ProductMinPrice
{
    /// <summary>CoreProduct id â€” also the Elasticsearch document _id.</summary>
    public int Id { get; set; }

    /// <summary>Cheapest price across every merchant currently offering this product.</summary>
    public decimal MinPrice { get; set; }

    /// <summary>
    /// Newest <c>recorded_at</c> among the observations behind <see cref="MinPrice"/>.
    /// Doubles as the watermark cursor for incremental syncing.
    /// </summary>
    public DateTime RecordedAt { get; set; }
}
