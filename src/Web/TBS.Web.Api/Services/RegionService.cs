using TBS.Web.Contracts;

namespace TBS.Web.Api.Services;

/// <summary>
/// Resolves the visitor's region and display currency.
///
/// Region is a personalisation layer, never a URL dimension: there is one
/// canonical URL per book regardless of where the visitor is. That keeps all
/// link equity on a single address and avoids the duplicate-content problem
/// that per-country URL variants create for two English-speaking markets.
/// </summary>
public sealed class RegionService(IConfiguration configuration)
{
    /// <summary>Countries with a currency mapping; others fall back to the default.</summary>
    private static readonly Dictionary<string, string> CountryCurrency =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["GB"] = SupportedCurrencies.Gbp,
            ["IE"] = SupportedCurrencies.Eur,
        };

    private static readonly Dictionary<string, string> CountryNames =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["GB"] = "United Kingdom",
            ["IE"] = "Ireland",
        };

    public string DefaultCurrency =>
        configuration["Fx:BaseCurrency"] ?? SupportedCurrencies.Gbp;

    /// <summary>
    /// Current region state.
    ///
    /// An explicit cookie choice always wins over detection: a visitor who has
    /// used the switcher must not be silently moved back by geolocation on the
    /// next request.
    /// </summary>
    public RegionStateDto Resolve(HttpContext context)
    {
        var cookie = ParseCookie(context.Request.Cookies[TbsCookies.Region]);

        if (cookie is not null)
        {
            return new RegionStateDto(
                CountryCode: cookie.Value.Country,
                CountryName: LookupName(cookie.Value.Country),
                CurrencyCode: cookie.Value.Currency,
                Detected: false,
                AvailableCurrencies: SupportedCurrencies.All);
        }

        var detected = DetectCountry(context);

        // Null country is a real, expected state, not an error. Googlebot
        // crawls from addresses that carry no meaningful region, and that
        // render is the one that gets indexed — it must show the full offer
        // list rather than an empty "nothing ships to you" page.
        return new RegionStateDto(
            CountryCode: detected,
            CountryName: LookupName(detected),
            CurrencyCode: CurrencyForCountry(detected),
            Detected: detected is not null,
            AvailableCurrencies: SupportedCurrencies.All);
    }

    public RegionStateDto Save(HttpContext context, SaveRegionRequest request)
    {
        var country = Normalise(request.CountryCode, 2);

        var currency = SupportedCurrencies.IsSupported(request.CurrencyCode)
            ? request.CurrencyCode!.ToUpperInvariant()
            : CurrencyForCountry(country);

        context.Response.Cookies.Append(
            TbsCookies.Region,
            $"c={country ?? string.Empty}|x={currency}",
            new CookieOptions
            {
                // Readable by script, so the switcher can render the current
                // selection without a request and without making the
                // server-rendered HTML visitor-specific.
                HttpOnly = false,
                Secure = true,
                SameSite = SameSiteMode.Lax,
                Expires = DateTimeOffset.UtcNow.AddYears(1),
                // Strictly necessary under PECR: it stores a preference the
                // user explicitly asked for by operating the switcher, so it is
                // exempt from consent. It carries no identifier.
                IsEssential = true,
                Path = "/",
            });

        return new RegionStateDto(
            country,
            LookupName(country),
            currency,
            Detected: false,
            AvailableCurrencies: SupportedCurrencies.All);
    }

    /// <summary>
    /// Best-effort country from CDN-supplied headers.
    ///
    /// No IP database and no lookup service: the address is never read for
    /// this purpose, so nothing personal is processed. Returns null when no
    /// header is present, which is the correct answer rather than a guess.
    /// A geolocation provider can be added later without changing callers.
    /// </summary>
    private static string? DetectCountry(HttpContext context)
    {
        foreach (var header in (string[])["CF-IPCountry", "X-Country-Code", "X-Vercel-IP-Country"])
        {
            var value = context.Request.Headers[header].ToString();

            if (value.Length == 2 && !string.Equals(value, "XX", StringComparison.OrdinalIgnoreCase))
                return value.ToUpperInvariant();
        }

        return null;
    }

    private string CurrencyForCountry(string? country) =>
        country is not null && CountryCurrency.TryGetValue(country, out var currency)
            ? currency
            : DefaultCurrency;

    private static string? LookupName(string? country) =>
        country is not null && CountryNames.TryGetValue(country, out var name) ? name : country;

    private static (string? Country, string Currency)? ParseCookie(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;

        string? country = null;
        string? currency = null;

        foreach (var part in raw.Split('|'))
        {
            var split = part.Split('=', 2);
            if (split.Length != 2) continue;

            if (split[0] == "c") country = Normalise(split[1], 2);
            else if (split[0] == "x" && SupportedCurrencies.IsSupported(split[1]))
                currency = split[1].ToUpperInvariant();
        }

        return currency is null ? null : (country, currency);
    }

    private static string? Normalise(string? value, int length) =>
        string.IsNullOrWhiteSpace(value) || value.Length != length
            ? null
            : value.ToUpperInvariant();
}
