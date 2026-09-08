using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace TBS.Web.Identity;

/// <summary>
/// Adds claims that authorisation policies depend on.
///
/// Two-factor status is surfaced as a claim so the merchant panel policy can be
/// evaluated from the cookie alone, without a database round trip on every
/// request. The claim is refreshed whenever the security stamp changes, so
/// disabling 2FA revokes panel access rather than leaving a stale cookie valid.
/// </summary>
public sealed class TbsUserClaimsPrincipalFactory(
    UserManager<TbsUser> userManager,
    RoleManager<TbsRole> roleManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<TbsUser, TbsRole>(userManager, roleManager, options)
{
    public const string TwoFactorEnabledClaim = "tbs:2fa";
    public const string PreferredCountryClaim = "tbs:country";
    public const string PreferredCurrencyClaim = "tbs:currency";

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(TbsUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);

        identity.AddClaim(new Claim(
            TwoFactorEnabledClaim,
            user.TwoFactorEnabled ? "true" : "false"));

        if (!string.IsNullOrWhiteSpace(user.PreferredCountry))
            identity.AddClaim(new Claim(PreferredCountryClaim, user.PreferredCountry));

        if (!string.IsNullOrWhiteSpace(user.PreferredCurrency))
            identity.AddClaim(new Claim(PreferredCurrencyClaim, user.PreferredCurrency));

        return identity;
    }
}
