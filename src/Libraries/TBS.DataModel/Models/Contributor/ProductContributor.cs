namespace TBS.DataModel.Models.Contributor;

/// <summary>
/// Links a contributor to a curated book in a specific role. Attached to core_products rather than
/// to a merchant listing because authorship is a fact about the book, not about one merchant's
/// listing of it - so only correlated listings can produce these rows.
/// </summary>
public class ProductContributor
{
    public int             CoreProductId    { get; set; }
    public int             ContributorId    { get; set; }
    public ContributorRole Role             { get; set; }

    /// <summary>
    /// Order within the role as the feed listed it, so co-translators render in printed order
    /// rather than in upsert order.
    /// </summary>
    public short           Position         { get; set; }

    /// <summary>Merchant that asserted this, kept so an unreliable feed's claims can be undone.</summary>
    public int?            SourceMerchantId { get; set; }

    public DateTimeOffset  CreatedAt        { get; set; }
}
