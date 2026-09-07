using System.Security.Claims;
using TBS.Web.Contracts.Consent;
using TBS.Web.DataAccess;
using TBS.Web.DataAccess.Models;

namespace TBS.Web.Api.Services;

/// <summary>Cookie names used by the site, and their consent classification.</summary>
public static class TbsCookies
{
    /// <summary>
    /// Pseudonymous consent subject id. Strictly necessary, and therefore
    /// exempt from consent: without it there is nowhere to record the visitor's
    /// choice, so requiring consent to store it would be circular.
    ///
    /// HttpOnly — nothing in the browser needs to read it.
    /// </summary>
    public const string ConsentSubject = "tbs_cs";

    /// <summary>
    /// The decision itself, in a compact readable form.
    ///
    /// Deliberately NOT HttpOnly, which is the one thing that keeps pages
    /// cacheable. The banner decides whether to appear from this cookie in the
    /// browser, so the server-rendered HTML stays byte-identical for every
    /// visitor and can be served from the ISR cache. Rendering banner state
    /// server-side would make every page personalised and defeat caching
    /// entirely.
    ///
    /// It carries no personal data — only which categories were accepted and
    /// against which policy version. The authoritative, auditable record lives
    /// in web.consent_records.
    /// </summary>
    public const string ConsentDecision = "tbs_consent";

    /// <summary>
    /// Region and currency preference. Strictly necessary — it delivers a
    /// service the user explicitly requested by using the region switcher.
    /// </summary>
    public const string Region = "tbs_region";

    /// <summary>
    /// Analytics session id. NOT exempt. Must never be set or read unless
    /// analytics consent has been granted.
    /// </summary>
    public const string AnalyticsSession = "tbs_session";
}

/// <summary>
/// Resolves and records the visitor's consent state.
/// </summary>
public sealed class ConsentService(IConsentRepository consent)
{
    /// <summary>Version of the banner text currently in force.</summary>
    public const string CurrentPolicyVersion = "2026-02-v1";

    /// <summary>
    /// How long a decision stands before the banner reappears.
    ///
    /// Twelve months, which is the period regulators across the EU and UK
    /// treat as the outer limit for consent remaining valid without being
    /// re-confirmed.
    /// </summary>
    private static readonly TimeSpan ConsentLifetime = TimeSpan.FromDays(365);

    /// <summary>
    /// Subject id from the cookie, or null when the visitor has none yet.
    /// Absent means no decision has been recorded, which is treated as refusal.
    /// </summary>
    public static Guid? ReadSubjectId(HttpContext context)
    {
        var raw = context.Request.Cookies[TbsCookies.ConsentSubject];

        return Guid.TryParse(raw, out var id) ? id : null;
    }

    /// <summary>
    /// Effective consent for this request.
    ///
    /// Every path that cannot establish a positive decision returns
    /// <see cref="ConsentStateDto.None"/>. Consent must be opt-in, so absence
    /// of evidence is refusal — silence is never agreement.
    /// </summary>
    public async Task<ConsentStateDto> GetAsync(HttpContext context, CancellationToken ct = default)
    {
        var subjectId = ReadSubjectId(context);
        if (subjectId is null) return ConsentStateDto.None;

        var record = await consent.GetLatestAsync(subjectId.Value, ct);
        if (record is null) return ConsentStateDto.None;

        // A decision made against superseded banner text is not consent to the
        // current purposes. Treating it as valid would be exactly the drift the
        // version field exists to catch.
        if (!string.Equals(record.PolicyVersion, CurrentPolicyVersion, StringComparison.Ordinal))
            return ConsentStateDto.None;

        return new ConsentStateDto(
            Analytics: record.Analytics,
            Marketing: record.Marketing,
            PolicyVersion: record.PolicyVersion,
            DecidedAt: record.GrantedAt);
    }

    /// <summary>
    /// Records a decision: appends the audit row and writes both cookies.
    /// </summary>
    public async Task<ConsentStateDto> RecordAsync(
        HttpContext context,
        SaveConsentRequest request,
        CancellationToken ct = default)
    {
        var subjectId = ReadSubjectId(context) ?? Guid.NewGuid();

        Guid? userId = null;
        if (context.User.Identity?.IsAuthenticated == true
            && Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsed))
        {
            userId = parsed;
        }

        var record = new ConsentRecord
        {
            SubjectId = subjectId,
            UserId = userId,
            PolicyVersion = CurrentPolicyVersion,
            Analytics = request.Analytics,
            Marketing = request.Marketing,
            CountryCode = ResolveCountry(context),
            // Truncated to fit the column; the value is only ever used to
            // characterise a disputed record, never parsed.
            UserAgent = Truncate(context.Request.Headers.UserAgent.ToString(), 512),
        };

        await consent.RecordAsync(record, ct);

        WriteCookies(context, subjectId, request);

        // Withdrawal must actually remove what it withdraws. Leaving the
        // analytics cookie in place after the user opts out would mean the
        // banner reports "off" while the identifier survives on their device,
        // which is precisely the failure regulators look for.
        if (!request.Analytics)
            context.Response.Cookies.Delete(TbsCookies.AnalyticsSession);

        return new ConsentStateDto(
            request.Analytics,
            request.Marketing,
            CurrentPolicyVersion,
            record.GrantedAt == default ? DateTime.UtcNow : record.GrantedAt);
    }

    private static void WriteCookies(
        HttpContext context, Guid subjectId, SaveConsentRequest request)
    {
        var expires = DateTimeOffset.UtcNow.Add(ConsentLifetime);

        context.Response.Cookies.Append(TbsCookies.ConsentSubject, subjectId.ToString(), new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax,
            Expires = expires,
            IsEssential = true,
            Path = "/",
        });

        // Readable by script on purpose: the banner needs it without a network
        // round trip, and it holds no personal data.
        context.Response.Cookies.Append(
            TbsCookies.ConsentDecision,
            $"v={CurrentPolicyVersion}|a={(request.Analytics ? 1 : 0)}|m={(request.Marketing ? 1 : 0)}",
            new CookieOptions
            {
                HttpOnly = false,
                Secure = true,
                SameSite = SameSiteMode.Lax,
                Expires = expires,
                IsEssential = true,
                Path = "/",
            });
    }

    /// <summary>
    /// Best-effort country, used to record which privacy regime applied.
    ///
    /// Reads a CDN-supplied header rather than doing any IP lookup, so no
    /// address is retained. Null when unknown, which is honest — guessing a
    /// jurisdiction into an audit record would be worse than leaving it blank.
    /// </summary>
    private static string? ResolveCountry(HttpContext context)
    {
        foreach (var header in (string[])["CF-IPCountry", "X-Country-Code", "X-Vercel-IP-Country"])
        {
            var value = context.Request.Headers[header].ToString();

            if (!string.IsNullOrWhiteSpace(value)
                && value.Length == 2
                && !string.Equals(value, "XX", StringComparison.OrdinalIgnoreCase))
            {
                return value.ToUpperInvariant();
            }
        }

        return null;
    }

    private static string? Truncate(string? value, int max) =>
        string.IsNullOrEmpty(value) ? null
        : value.Length <= max ? value
        : value[..max];
}
