namespace TBS.DataModel.Models.Contributor;

/// <summary>
/// Maps a merchant feed detail attribute key (e.g. "Translated by") to a role. Data-driven rather
/// than hardcoded because merchants name these inconsistently and a new merchant must be
/// accommodated by an operator, not a deploy - same rationale as promotion_rules.
/// </summary>
public class ContributorRoleMapping
{
    public int             Id                     { get; set; }

    /// <summary>Display form shown in TBS.Admin.</summary>
    public string          AttributeKey           { get; set; } = string.Empty;

    /// <summary>Lower-cased lookup key. Unique.</summary>
    public string          NormalisedAttributeKey { get; set; } = string.Empty;

    public ContributorRole Role                   { get; set; }
    public bool            IsActive               { get; set; } = true;
    public DateTimeOffset  CreatedAt              { get; set; }
}
