namespace TBS.Web.Contracts;

/// <summary>
/// The visitor's region and currency selection, resolved server-side.
/// </summary>
/// <param name="CountryCode">
/// ISO 3166-1 alpha-2 for the effective region, or null when undetermined.
///
/// Null is a real, expected state rather than an error: Googlebot crawls from
/// addresses that carry no meaningful region, and that is the render which gets
/// indexed. It must show the full offer list, not an empty one.
/// </param>
/// <param name="CountryName">Display name for the switcher, or null.</param>
/// <param name="CurrencyCode">
/// Currency chosen for the indicative converted figures. Merchant native
/// currency remains authoritative regardless of this value.
/// </param>
/// <param name="Detected">
/// True when the region came from IP geolocation rather than an explicit
/// choice. Drives the one-time "we think you're in X" prompt, which must not be
/// shown again once the visitor has chosen.
/// </param>
/// <param name="AvailableCurrencies">Currencies with a usable cached rate.</param>
public sealed record RegionStateDto(
    string? CountryCode,
    string? CountryName,
    string CurrencyCode,
    bool Detected,
    IReadOnlyList<string> AvailableCurrencies);

/// <summary>Explicitly sets the visitor's region and currency.</summary>
public sealed record SaveRegionRequest(string? CountryCode, string? CurrencyCode);
