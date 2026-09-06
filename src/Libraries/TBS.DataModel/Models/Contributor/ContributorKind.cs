namespace TBS.DataModel.Models.Contributor;

/// <summary>
/// Whether the contributor is a human or a corporate body. Feeds rarely distinguish these, so
/// extraction leaves this Unknown; it exists for the later authority-anchoring pass, where
/// VIAF/ISNI do distinguish them.
/// </summary>
public enum ContributorKind : short
{
    Unknown      = 0,
    Person       = 1,
    Organisation = 2,
}
