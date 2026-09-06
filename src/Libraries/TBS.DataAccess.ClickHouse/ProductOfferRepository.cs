using ClickHouse.Client.Utility;
using Microsoft.Extensions.Logging;

namespace TBS.DataAccess.ClickHouse;

/// <inheritdoc cref="IProductOfferRepository"/>
public class ProductOfferRepository(
    ClickHouseConnectionFactory connectionFactory,
    ILogger<ProductOfferRepository> logger) : IProductOfferRepository
{
    public async Task<IReadOnlyList<ProductOffer>> GetOffersAsync(
        long coreProductId, CancellationToken ct = default)
    {
        // LIMIT 1 BY merchant_id is the ClickHouse idiom for "latest row per
        // group": it keeps the first row per merchant after the ORDER BY, which
        // avoids the self-join or window function the same query would need
        // elsewhere. price_entries is ordered by (core_product_id, merchant_id,
        // ...) so this stays a range scan on the primary key.
        //
        // Deliberately reads only price_entries. merchant_products carries
        // availability and condition, but its presence in the thebooksaver_rt
        // database is not guaranteed, and a join against a table that may not
        // exist would fail the whole product page rather than degrade it.
        // Availability is surfaced as unknown until that is confirmed.
        const string sql = """
            SELECT merchant_id, external_id, merchant_url, price, currency, recorded_at
            FROM   thebooksaver_rt.price_entries
            WHERE  core_product_id = {coreProductId:Int64}
            ORDER  BY merchant_id, recorded_at DESC
            LIMIT  1 BY merchant_id
            """;

        var offers = new List<ProductOffer>();

        try
        {
            await using var connection = connectionFactory.CreateConnection();
            await connection.OpenAsync(ct);

            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.AddParameter("coreProductId", "Int64", coreProductId);

            await using var reader = await command.ExecuteReaderAsync(ct);

            while (await reader.ReadAsync(ct))
            {
                offers.Add(new ProductOffer(
                    MerchantId:  reader.GetInt32(0),
                    ExternalId:  reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                    MerchantUrl: reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                    Price:       reader.GetDecimal(3),
                    // No currency fallback. An assumed currency renders as a
                    // believable but wrong price, which on a price comparison
                    // site is worse than showing nothing.
                    Currency:    reader.IsDBNull(4) ? string.Empty : reader.GetString(4),
                    RecordedAt:  reader.GetDateTime(5)));
            }
        }
        catch (Exception ex)
        {
            // A product page without live offers is degraded but still useful
            // and still indexable; a 500 is neither.
            logger.LogError(ex, "Failed to read offers for core product {CoreProductId}.", coreProductId);
            return [];
        }

        return offers
            .OrderBy(o => o.Price)
            .ToList();
    }
}
