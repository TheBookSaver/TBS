using Microsoft.AspNetCore.Identity;

namespace TBS.Web.Identity;

/// <summary>
/// Application role. Mirrors identity.roles.
///
/// Roles here are coarse and site-wide (shopper, merchant, staff). Per-merchant
/// permissions are deliberately NOT modelled as roles — they live in
/// web.merchant_users, because they are relationships between a user and a
/// specific merchant rather than global capabilities. Encoding them as roles
/// would mean a claim per merchant in every cookie.
/// </summary>
public sealed class TbsRole : IdentityRole<Guid>
{
    public TbsRole() { }

    public TbsRole(string roleName) : base(roleName) { }
}

/// <summary>Site-wide role names.</summary>
public static class TbsRoles
{
    public const string Shopper = "shopper";
    public const string Merchant = "merchant";
    public const string Staff = "staff";
}
