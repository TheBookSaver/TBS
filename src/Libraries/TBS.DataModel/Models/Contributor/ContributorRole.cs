namespace TBS.DataModel.Models.Contributor;

/// <summary>
/// Role a contributor played on a specific book. Persisted as smallint in product_contributors;
/// values are stable and must never be renumbered (see M0026_CreateContributors).
/// </summary>
public enum ContributorRole : short
{
    Unknown     = 0,
    Author      = 1,
    Translator  = 2,
    Editor      = 3,
    Illustrator = 4,
    Narrator    = 5,
}
