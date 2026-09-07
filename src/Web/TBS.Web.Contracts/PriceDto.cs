namespace TBS.Web.Contracts;

/// <summary>
/// A price as shown to the user.
///
/// The shape enforces the rule that the merchant's own currency is
/// authoritative. <see cref="Amount"/> and <see cref="Currency"/> are what the
/// merchant actually charges; the Approx* fields are a convenience only.
///
/// They are modelled as separate, nullable fields rather than as a second
/// PriceDto on purpose. A converted figure is not a price — it is not payable,
/// the card issuer's rate will differ, and shipping or customs may apply. Giving
/// it the same type would invite a caller to treat the two as interchangeable
/// and display a converted value as though it were the real one, which for a
/// price comparison site is both a trust problem and a regulatory one.
///
/// All Approx* fields are null together whenever conversion is unavailable or
/// the cached rate is too old, so the UI simply shows nothing rather than a
/// stale number presented as current.
/// </summary>
/// <param name="Amount">Authoritative amount charged by the merchant.</param>
/// <param name="Currency">ISO 4217 code of the authoritative amount.</param>
/// <param name="ApproxAmount">Indicative converted amount, or null.</param>
/// <param name="ApproxCurrency">ISO 4217 code of the converted amount, or null.</param>
/// <param name="ApproxRateDate">
/// ECB publication date of the rate used. Exposed so the UI can attribute the
/// figure and so a support query about a converted price is answerable.
/// </param>
public sealed record PriceDto(
    decimal Amount,
    string Currency,
    decimal? ApproxAmount = null,
    string? ApproxCurrency = null,
    DateOnly? ApproxRateDate = null);
