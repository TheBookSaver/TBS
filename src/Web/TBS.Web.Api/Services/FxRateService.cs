using System.Text.Json.Serialization;
using TBS.Web.Contracts;
using TBS.Web.DataAccess;
using TBS.Web.DataAccess.Models;

namespace TBS.Web.Api.Services;

/// <summary>Frankfurter's response shape for /v1/latest.</summary>
internal sealed record FrankfurterResponse(
    [property: JsonPropertyName("base")] string Base,
    [property: JsonPropertyName("date")] DateOnly Date,
    [property: JsonPropertyName("rates")] Dictionary<string, decimal> Rates);

/// <summary>
/// Supplies ECB reference rates for display-only currency conversion.
///
/// Reads from the database rather than calling upstream per request, so a
/// Frankfurter outage never reaches a visitor. <see cref="FxRefreshService"/>
/// keeps the stored rates current in the background.
///
/// These rates are never used to compute a price a user pays. The merchant's
/// own currency is authoritative everywhere; this only produces the muted
/// "≈ €15.20" hint beside it.
/// </summary>
public sealed class FxRateService(
    IFxRateRepository repository,
    IConfiguration configuration,
    ILogger<FxRateService> logger)
{
    public string BaseCurrency =>
        configuration["Fx:BaseCurrency"] ?? SupportedCurrencies.Gbp;

    private int MaxRateAgeDays => configuration.GetValue("Fx:MaxRateAgeDays", 7);

    public async Task<FxRatesDto> GetRatesAsync(CancellationToken ct = default)
    {
        var stored = await repository.GetLatestForBaseAsync(BaseCurrency, ct);

        if (stored.Count == 0)
        {
            logger.LogWarning("No FX rates cached for base {Base}; conversion disabled.", BaseCurrency);
            return new FxRatesDto(BaseCurrency, new Dictionary<string, decimal>(), null, Stale: true);
        }

        var newest = stored.Max(r => r.EcbDate);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // The ECB publishes on working days only, so a rate a few days old
        // across a weekend or holiday is normal rather than a fault. Past the
        // configured limit the rates are reported stale and the UI drops the
        // converted figure instead of showing an outdated one as current.
        var stale = newest < today.AddDays(-MaxRateAgeDays);

        var rates = stored
            .Where(r => SupportedCurrencies.IsSupported(r.QuoteCurrency))
            .ToDictionary(r => r.QuoteCurrency, r => r.Rate, StringComparer.OrdinalIgnoreCase);

        // The base converts to itself at parity. Included explicitly so the
        // client can look up any supported currency without special-casing.
        rates[BaseCurrency] = 1m;

        return new FxRatesDto(BaseCurrency, rates, newest, stale);
    }
}

/// <summary>
/// Refreshes the cached ECB rates on a timer.
///
/// Failure is logged and retried, never propagated: the previously stored
/// rates remain in use, and a stale hint is far better than a product page
/// that will not render.
/// </summary>
public sealed class FxRefreshService(
    IHttpClientFactory httpClientFactory,
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<FxRefreshService> logger) : BackgroundService
{
    public const string HttpClientName = "frankfurter";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromHours(configuration.GetValue("Fx:RefreshHours", 12));

        while (!stoppingToken.IsCancellationRequested)
        {
            await RefreshAsync(stoppingToken);

            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task RefreshAsync(CancellationToken ct)
    {
        var baseCurrency = configuration["Fx:BaseCurrency"] ?? SupportedCurrencies.Gbp;

        try
        {
            var client = httpClientFactory.CreateClient(HttpClientName);

            // Only the currencies actually offered are requested, keeping the
            // stored set to what the UI can display.
            var symbols = string.Join(
                ',',
                SupportedCurrencies.All.Where(c =>
                    !string.Equals(c, baseCurrency, StringComparison.OrdinalIgnoreCase)));

            if (symbols.Length == 0) return;

            var response = await client.GetFromJsonAsync<FrankfurterResponse>(
                $"v1/latest?base={baseCurrency}&symbols={symbols}", ct);

            if (response is null || response.Rates.Count == 0)
            {
                logger.LogWarning("Frankfurter returned no rates for base {Base}.", baseCurrency);
                return;
            }

            var rates = response.Rates
                .Select(kvp => new FxRate
                {
                    BaseCurrency = baseCurrency,
                    QuoteCurrency = kvp.Key,
                    Rate = kvp.Value,
                    EcbDate = response.Date,
                })
                .ToList();

            using var scope = scopeFactory.CreateScope();
            var repository = scope.ServiceProvider.GetRequiredService<IFxRateRepository>();

            await repository.UpsertAsync(rates, ct);

            logger.LogInformation(
                "Refreshed {Count} FX rates for base {Base}, ECB date {Date}.",
                rates.Count, baseCurrency, response.Date);
        }
        catch (Exception ex)
        {
            // Deliberately swallowed. The previously cached rates stay in use,
            // and currency conversion is a display convenience — it must never
            // be able to take the site down.
            logger.LogError(ex, "Failed to refresh FX rates for base {Base}.", baseCurrency);
        }
    }
}
