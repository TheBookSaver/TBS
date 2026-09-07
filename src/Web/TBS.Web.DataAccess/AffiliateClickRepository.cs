using TBS.Web.DataAccess.Models;
using Dapper;

namespace TBS.Web.DataAccess;

/// <inheritdoc cref="IAffiliateClickRepository"/>
public sealed class AffiliateClickRepository(WebConnectionFactory connections) : IAffiliateClickRepository
{
    static AffiliateClickRepository() => WebDataAccessInitializer.Ensure();

    public async Task RecordAsync(AffiliateClick click, CancellationToken ct = default)
    {
        // DO NOTHING, not DO UPDATE: the first write describes what the user was
        // actually shown at the moment they clicked, and a retry must not be able
        // to revise it.
        const string sql = """
            INSERT INTO web.affiliate_clicks
                (click_id, user_id, product_id, merchant_id,
                 offer_price, offer_currency, ip_hash, salt_epoch, country_code)
            VALUES
                (@ClickId, @UserId, @ProductId, @MerchantId,
                 @OfferPrice, @OfferCurrency, @IpHash, @SaltEpoch, @CountryCode)
            ON CONFLICT (click_id) DO NOTHING
            """;

        await using var conn = connections.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(sql, click, cancellationToken: ct));
    }

    public async Task<AffiliateClick?> GetAsync(Guid clickId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT click_id, user_id, product_id, merchant_id, offer_price,
                   offer_currency, ip_hash, salt_epoch, country_code, created_at
            FROM web.affiliate_clicks
            WHERE click_id = @ClickId
            """;

        await using var conn = connections.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<AffiliateClick>(
            new CommandDefinition(sql, new { ClickId = clickId }, cancellationToken: ct));
    }

    public async Task<int> CountRecentByIpHashAsync(
        byte[] ipHash, string saltEpoch, DateTime sinceUtc, CancellationToken ct = default)
    {
        const string sql = """
            SELECT COUNT(*)
            FROM web.affiliate_clicks
            WHERE ip_hash = @IpHash
              AND salt_epoch = @SaltEpoch
              AND created_at >= @SinceUtc
            """;

        await using var conn = connections.CreateConnection();
        return await conn.ExecuteScalarAsync<int>(
            new CommandDefinition(sql, new { IpHash = ipHash, SaltEpoch = saltEpoch, SinceUtc = sinceUtc }, cancellationToken: ct));
    }

    public async Task<int> PurgeIpHashesOlderThanAsync(DateTime cutoffUtc, CancellationToken ct = default)
    {
        const string sql = """
            UPDATE web.affiliate_clicks
            SET ip_hash = NULL, salt_epoch = NULL
            WHERE created_at < @CutoffUtc
              AND ip_hash IS NOT NULL
            """;

        await using var conn = connections.CreateConnection();
        return await conn.ExecuteAsync(
            new CommandDefinition(sql, new { CutoffUtc = cutoffUtc }, cancellationToken: ct));
    }
}
