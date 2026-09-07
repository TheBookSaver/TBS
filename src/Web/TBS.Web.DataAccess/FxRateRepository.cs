using TBS.Web.DataAccess.Models;
using Dapper;

namespace TBS.Web.DataAccess;

/// <inheritdoc cref="IFxRateRepository"/>
public sealed class FxRateRepository(WebConnectionFactory connections) : IFxRateRepository
{
    static FxRateRepository() => WebDataAccessInitializer.Ensure();

    public async Task<FxRate?> GetLatestAsync(
        string baseCurrency, string quoteCurrency, CancellationToken ct = default)
    {
        const string sql = """
            SELECT id, base_currency, quote_currency, rate, ecb_date, fetched_at
            FROM web.fx_rates
            WHERE base_currency = @BaseCurrency AND quote_currency = @QuoteCurrency
            ORDER BY ecb_date DESC
            LIMIT 1
            """;

        await using var conn = connections.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<FxRate>(
            new CommandDefinition(sql, new { BaseCurrency = baseCurrency, QuoteCurrency = quoteCurrency }, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<FxRate>> GetLatestForBaseAsync(
        string baseCurrency, CancellationToken ct = default)
    {
        // DISTINCT ON keeps only the newest row per quote currency, so one
        // round trip warms the whole conversion table for a request.
        const string sql = """
            SELECT DISTINCT ON (quote_currency)
                   id, base_currency, quote_currency, rate, ecb_date, fetched_at
            FROM web.fx_rates
            WHERE base_currency = @BaseCurrency
            ORDER BY quote_currency, ecb_date DESC
            """;

        await using var conn = connections.CreateConnection();
        var rows = await conn.QueryAsync<FxRate>(
            new CommandDefinition(sql, new { BaseCurrency = baseCurrency }, cancellationToken: ct));

        return rows.AsList();
    }

    public async Task UpsertAsync(IReadOnlyCollection<FxRate> rates, CancellationToken ct = default)
    {
        if (rates.Count == 0) return;

        const string sql = """
            INSERT INTO web.fx_rates (base_currency, quote_currency, rate, ecb_date)
            VALUES (@BaseCurrency, @QuoteCurrency, @Rate, @EcbDate)
            ON CONFLICT (base_currency, quote_currency, ecb_date)
            DO UPDATE SET rate = EXCLUDED.rate, fetched_at = now()
            """;

        await using var conn = connections.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(sql, rates, cancellationToken: ct));
    }
}
