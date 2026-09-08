using System.Net;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace TBS.Web.Identity;

/// <summary>Authorisation policy names.</summary>
public static class TbsPolicies
{
    /// <summary>
    /// Required for every merchant panel endpoint. Demands the merchant role
    /// *and* an active second factor.
    /// </summary>
    public const string MerchantPanel = "merchant-panel";

    public const string Staff = "staff";
}

public static class IdentityServiceCollectionExtensions
{
    public static IServiceCollection AddTbsWebIdentity(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("UsersDb")
            ?? throw new InvalidOperationException("Connection string 'UsersDb' not found.");

        services.AddDbContext<TbsIdentityDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                // Identity's migration history is kept in its own schema so it
                // can never be confused with the FluentMigrator VersionInfo
                // table that tracks the web.* migrations.
                npgsql.MigrationsHistoryTable("__ef_migrations_history", TbsIdentityDbContext.Schema)));

        services
            .AddIdentity<TbsUser, TbsRole>(options =>
            {
                // ── Password policy ──────────────────────────────────────────
                // Length is weighted over composition, following current NIST
                // guidance: mandatory symbol/case rules push users toward
                // predictable substitutions ("Password1!") and toward reuse,
                // measurably weakening real-world passwords. Length plus
                // lockout plus breach-resistant hashing does more.
                options.Password.RequiredLength = 10;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredUniqueChars = 4;

                // ── Lockout ──────────────────────────────────────────────────
                // The real defence against online guessing. Applies to new
                // accounts by default, which is what makes it effective.
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.Lockout.AllowedForNewUsers = true;

                // ── Sign-in ──────────────────────────────────────────────────
                // Confirmed email is required: an unverified address means a
                // password reset cannot be delivered and price alerts silently
                // fail, so the account is not usable anyway.
                options.SignIn.RequireConfirmedEmail = true;

                options.User.RequireUniqueEmail = true;
            })
            .AddEntityFrameworkStores<TbsIdentityDbContext>()
            .AddUserManager<UserManager<TbsUser>>()
            .AddClaimsPrincipalFactory<TbsUserClaimsPrincipalFactory>()
            // Supplies the TOTP authenticator and the email/reset token providers.
            .AddDefaultTokenProviders();

        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "tbs.auth";

            // Unreadable from JavaScript, so an XSS bug cannot exfiltrate the
            // session. This is the whole reason for preferring cookies over
            // tokens held in localStorage.
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;

            // Lax rather than Strict: the cookie must survive the return leg of
            // the Google sign-in redirect, which Strict would drop. Lax still
            // blocks cross-site POST, which is the CSRF case that matters.
            options.Cookie.SameSite = SameSiteMode.Lax;

            options.ExpireTimeSpan = TimeSpan.FromDays(14);
            options.SlidingExpiration = true;

            // The default handler answers an unauthenticated API call with a
            // 302 to an HTML login page. A fetch() from the Next.js frontend
            // would follow it and try to parse a login page as JSON, producing
            // a parse error instead of an auth error. Status codes are returned
            // instead; the frontend decides where to send the user.
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = (int)HttpStatusCode.Unauthorized;
                return Task.CompletedTask;
            };

            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = (int)HttpStatusCode.Forbidden;
                return Task.CompletedTask;
            };
        });

        // Revoke sessions promptly after a password change, 2FA change or
        // sign-out-everywhere. The default is 30 minutes, which is a long time
        // for a stolen session to stay live after the user has reacted to it.
        services.Configure<SecurityStampValidatorOptions>(options =>
            options.ValidationInterval = TimeSpan.FromMinutes(5));

        AddGoogleIfConfigured(services, configuration);

        services.AddAuthorizationBuilder()
            .AddPolicy(TbsPolicies.MerchantPanel, policy =>
            {
                policy.RequireAuthenticatedUser();
                policy.RequireRole(TbsRoles.Merchant);
                // Merchants can read commercial data and change regional
                // settings, so a compromised merchant login is far more costly
                // than a compromised shopper login. The second factor is a
                // requirement of entry, not an option in a settings page.
                policy.RequireClaim(TbsUserClaimsPrincipalFactory.TwoFactorEnabledClaim, "true");
            })
            .AddPolicy(TbsPolicies.Staff, policy =>
            {
                policy.RequireAuthenticatedUser();
                policy.RequireRole(TbsRoles.Staff);
                policy.RequireClaim(TbsUserClaimsPrincipalFactory.TwoFactorEnabledClaim, "true");
            });

        services.AddScoped<ITbsEmailSender, ConsoleEmailSender>();

        return services;
    }

    /// <summary>
    /// Registers Google sign-in only when credentials are present.
    ///
    /// Registering unconditionally throws at startup when the secrets are
    /// absent, which would make the API impossible to run locally without
    /// Google credentials for a feature that is optional.
    /// </summary>
    private static void AddGoogleIfConfigured(IServiceCollection services, IConfiguration configuration)
    {
        var clientId = configuration["Authentication:Google:ClientId"];
        var clientSecret = configuration["Authentication:Google:ClientSecret"];

        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
            return;

        services.AddAuthentication().AddGoogle(options =>
        {
            options.ClientId = clientId;
            options.ClientSecret = clientSecret;
            options.CallbackPath = "/api/auth/google/callback";

            // Correlation cookie for the OAuth round trip. Must be SameSite=Lax
            // so it survives Google's redirect back to the site; Strict would
            // drop it and every sign-in would fail correlation.
            options.CorrelationCookie.SameSite = SameSiteMode.Lax;
            options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.Always;
        });
    }
}
