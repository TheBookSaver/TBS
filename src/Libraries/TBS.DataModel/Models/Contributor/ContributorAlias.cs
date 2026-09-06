namespace TBS.DataModel.Models.Contributor;

/// <summary>
/// A surface form under which a contributor has been seen. Never discarded: aliases are both the
/// match key for subsequent feed pulls and search surface, since transliteration variants
/// ("Dostoevsky" / "Dostoyevsky") are distinct queries that must reach the same book.
/// </summary>
public class ContributorAlias
{
    public int     Id               { get; set; }
    public int     ContributorId    { get; set; }

    /// <summary>Verbatim as it appeared in the feed.</summary>
    public string  Alias            { get; set; } = string.Empty;

    /// <summary>Match key. Globally unique - see Contributor for what that implies.</summary>
    public string  NormalisedAlias  { get; set; } = string.Empty;

    /// <summary>Which merchant supplied this form. Null if the merchant row was since deleted.</summary>
    public int?    SourceMerchantId { get; set; }

    /// <summary>Observation count, used to pick the canonical display form.</summary>
    public int     TimesSeen        { get; set; } = 1;

    public DateTimeOffset CreatedAt { get; set; }
}
