namespace TBS.Web.DataAccess.Models;

/// <summary>
/// Grants a user access to a merchant's data in the merchant panel.
/// Mirrors web.merchant_users.
/// </summary>
public sealed class MerchantUser
{
    public int Id { get; set; }
    public Guid UserId { get; set; }

    /// <summary>
    /// merchants.id in the operational database. No foreign key exists across
    /// instances, so this may reference a merchant that no longer exists.
    /// </summary>
    public int MerchantId { get; set; }

    /// <summary>owner | manager | viewer</summary>
    public string Role { get; set; } = MerchantRoles.Viewer;

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>
/// Role names as stored in web.merchant_users.role. Kept as constants rather
/// than an enum because the column is text: an enum would silently map unknown
/// future values to whatever happens to be zero, which for an authorisation
/// field would fail open.
/// </summary>
public static class MerchantRoles
{
    public const string Owner = "owner";
    public const string Manager = "manager";
    public const string Viewer = "viewer";
}
