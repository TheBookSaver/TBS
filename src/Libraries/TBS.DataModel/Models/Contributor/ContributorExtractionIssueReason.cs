namespace TBS.DataModel.Models.Contributor;

/// <summary>
/// Why extraction declined to produce a contributor from a detail attribute. Persisted as smallint;
/// values are stable and must never be renumbered (see M0026_CreateContributors).
/// </summary>
public enum ContributorExtractionIssueReason : short
{
    /// <summary>No active contributor_role_mappings row for this attribute key.</summary>
    UnmappedAttributeKey  = 0,

    /// <summary>Value could not be resolved to a name with acceptable confidence.</summary>
    UnparseableName       = 1,

    /// <summary>
    /// Value contained commas but no unambiguous separator, so it could be either one inverted
    /// name ("Smith, John") or several names. Refused rather than guessed.
    /// </summary>
    AmbiguousSeparator    = 2,

    /// <summary>Value was non-empty but normalised to nothing (punctuation or placeholder only).</summary>
    EmptyAfterNormalisation = 3,
}
