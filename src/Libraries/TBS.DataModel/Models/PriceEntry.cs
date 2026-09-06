namespace TBS.DataModel.Models;

/// <summary>
/// A price snapshot written to ClickHouse B The Book Saver_rt.price_entries by TBS.Services.PriceCollector.
/// core_product_id is set at write time by joining against ClickHouse A product_core_mapping â€”
/// only products that are already correlated generate price entries.
/// Rows with core_product_id = 0 are excluded by mv_latest_prices and TBS.Services.ElasticSync.
/// </summary>
public class PriceEntry
{
    public int      MerchantId      { get; set; }
    public string   ExternalId      { get; set; } = string.Empty;
    public string?  SellerName      { get; set; }
    public long     CoreProductId   { get; set; }
    public decimal  Price           { get; set; }
    public string   Currency        { get; set; } = "GBP";
    public DateTime RecordedAt      { get; set; }

    /// <summary>
    /// Destination URL for this offer, as supplied by the feed. Stored here so the
    /// product detail page can render "buy" links from a single ClickHouse B read
    /// instead of joining back to ClickHouse A on every page view.
    ///
    /// Feed affiliate links contain unfilled placeholders; TBS.Services.CoreApi's /out redirect
    /// substitutes those at click time.
    /// </summary>
    public string?  MerchantUrl     { get; set; }
}
