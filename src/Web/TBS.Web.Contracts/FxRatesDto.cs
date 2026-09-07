namespace TBS.Web.Contracts;

/// <summary>
/// Published exchange rates for client-side display conversion.
///
/// Returned as a separate, visitor-independent resource rather than being
/// folded into prices on search and product responses. Converting server-side
/// would make every response vary by the visitor's chosen currency, which
/// either fragments the ISR cache per currency or — far worse — serves one
/// visitor's currency view to another. Rates are identical for everyone, so
/// this endpoint caches once and the browser does the arithmetic.
/// </summary>
/// <param name="Base">ISO 4217 base currency all rates are expressed against.</param>
/// <param name="Rates">Quote currency to multiplier.</param>
/// <param name="EcbDate">
/// ECB publication date of the rates. Exposed so the UI can attribute the
/// figure and so a query about a converted price is answerable after the fact.
/// </param>
/// <param name="Stale">
/// True when the newest rate is older than the configured limit. The client
/// must then suppress converted figures entirely rather than present an
/// out-of-date number as current.
/// </param>
public sealed record FxRatesDto(
    string Base,
    IReadOnlyDictionary<string, decimal> Rates,
    DateOnly? EcbDate,
    bool Stale);

/// <summary>Currencies the site can display, in menu order.</summary>
public static class SupportedCurrencies
{
    public const string Gbp = "GBP";
    public const string Eur = "EUR";

    public static readonly IReadOnlyList<string> All = [Gbp, Eur];

    public static bool IsSupported(string? code) =>
        code is not null && All.Contains(code.ToUpperInvariant());
}
