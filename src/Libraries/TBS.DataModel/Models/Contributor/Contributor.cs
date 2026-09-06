namespace TBS.DataModel.Models.Contributor;

/// <summary>
/// A canonical author, translator, editor, illustrator or narrator. Written by
/// the contributor extractor from merchant feed detail attributes.
///
/// Identity here is name-level, not person-level: two people sharing a normalised name are one
/// row, because feed data carries nothing that could separate them. See
/// M0026_CreateContributors for the full reasoning and the constraint that enforces it.
/// Do not publish an indexable page backed by a contributor until authority anchoring exists.
/// </summary>
public class Contributor
{
    public int    Id             { get; set; }

    /// <summary>
    /// Display form. Chosen from the observed aliases by frequency; see ContributorNameParser.
    /// </summary>
    public string CanonicalName  { get; set; } = string.Empty;

    /// <summary>
    /// Case-folded, diacritic-stripped, whitespace-collapsed, un-inverted match key.
    /// Unique across the table - this is the identity decision.
    /// </summary>
    public string NormalisedName { get; set; } = string.Empty;

    public ContributorKind Kind  { get; set; } = ContributorKind.Unknown;

    // Authority identifiers. All null until the OpenLibrary/VIAF anchoring pass is built.
    public string? OpenLibraryKey { get; set; }
    public string? ViafId         { get; set; }
    public string? Isni           { get; set; }

    /// <summary>Manual publishing gate. Never written by automated extraction.</summary>
    public bool   IsActive       { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
