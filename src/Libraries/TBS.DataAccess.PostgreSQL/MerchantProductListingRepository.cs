using System.Text;
using TBS.DataModel.Models.Product;
using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace TBS.DataAccess.PostgreSQL;

/// <summary>
/// See IMerchantProductListingRepository and M0008_CreateMerchantProductListings for the full
/// upsert/merge semantics (volatile-overwrite vs. enrichment-COALESCE vs. jsonb "||" vs.
/// never-touch correlation/is_active fields).
/// </summary>
public class MerchantProductListingRepository(
    IConfiguration configuration,
    ILogger<MerchantProductListingRepository> logger) : IMerchantProductListingRepository
{
    static MerchantProductListingRepository() => PostgreSqlDataAccessInitializer.Ensure();
    // Bounds how many rows go into a single multi-row INSERT statement, to keep statement size
    // and parameter count reasonable for very large promotion batches.
    private const int BatchChunkSize = 500;

    private NpgsqlConnection CreateConnection() =>
        new(configuration.GetConnectionString("PostgreSQL"));

    public async Task PromoteBatchAsync(IReadOnlyCollection<MerchantProductListing> listings, CancellationToken ct = default)
    {
        if (listings.Count == 0)
            return;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        // One transaction for the whole batch.
        //
        // The legacy implementation chunked the insert and let each chunk
        // auto-commit, so a failure part-way through left the earlier chunks
        // committed and the rest not. A promotion run is a unit of work: a
        // merchant is either promoted or it is not. Partial promotion is worse
        // than none, because the next cycle's filter evaluation sees a mixture
        // of old and new state and there is nothing recording where it stopped.
        //
        // Notably GetCoreProductIdsAsync in this same class already used an
        // explicit transaction, so the two halves of the class disagreed about
        // whether transactions mattered. See docs/audit-findings.md section 2.5.
        //
        // Chunking is retained: it bounds statement size and parameter count,
        // which is a protocol concern, not a durability one. The chunks now all
        // commit together.
        await using var tx = await conn.BeginTransactionAsync(ct);

        foreach (var chunk in listings.Chunk(BatchChunkSize))
        {
            var sql = new StringBuilder("""
                INSERT INTO merchant_products
                    (merchant_id, external_id, title, availability, price, currency, sale_price,
                     description, link, image_link, gtin, mpn, brand, condition, is_adult,
                     google_product_category, product_type, item_group_id, product_detail_json,
                     sell_rank, seller_name, seller_price, last_seen_at)
                VALUES
                """);

            var parameters = new DynamicParameters();

            for (var i = 0; i < chunk.Length; i++)
            {
                var l = chunk[i];
                if (i > 0) sql.Append(',');

                sql.Append($"""

                    (@MerchantId{i}, @ExternalId{i}, @Title{i}, @Availability{i}, @Price{i}, @Currency{i}, @SalePrice{i},
                     @Description{i}, @Link{i}, @ImageLink{i}, @Gtin{i}, @Mpn{i}, @Brand{i}, @Condition{i}, @IsAdult{i},
                     @GoogleProductCategory{i}, @ProductType{i}, @ItemGroupId{i}, @ProductDetailJson{i}::jsonb,
                     @SellRank{i}, @SellerName{i}, @SellerPrice{i}, @LastSeenAt{i})
                    """);

                parameters.Add($"MerchantId{i}", l.MerchantId);
                parameters.Add($"ExternalId{i}", l.ExternalId);
                parameters.Add($"Title{i}", l.Title);
                parameters.Add($"Availability{i}", l.Availability);
                parameters.Add($"Price{i}", l.Price);
                parameters.Add($"Currency{i}", l.Currency);
                parameters.Add($"SalePrice{i}", l.SalePrice);
                parameters.Add($"Description{i}", l.Description);
                parameters.Add($"Link{i}", l.Link);
                parameters.Add($"ImageLink{i}", l.ImageLink);
                parameters.Add($"Gtin{i}", l.Gtin);
                parameters.Add($"Mpn{i}", l.Mpn);
                parameters.Add($"Brand{i}", l.Brand);
                parameters.Add($"Condition{i}", l.Condition);
                parameters.Add($"IsAdult{i}", l.IsAdult);
                parameters.Add($"GoogleProductCategory{i}", l.GoogleProductCategory);
                parameters.Add($"ProductType{i}", l.ProductType);
                parameters.Add($"ItemGroupId{i}", l.ItemGroupId);
                parameters.Add($"ProductDetailJson{i}", string.IsNullOrWhiteSpace(l.ProductDetailJson) ? "{}" : l.ProductDetailJson);
                parameters.Add($"SellRank{i}", l.SellRank);
                parameters.Add($"SellerName{i}", l.SellerName);
                parameters.Add($"SellerPrice{i}", l.SellerPrice);
                parameters.Add($"LastSeenAt{i}", l.LastSeenAt == default ? DateTime.UtcNow : l.LastSeenAt);
            }

            sql.Append("""

                ON CONFLICT (merchant_id, external_id) DO UPDATE SET
                    -- Volatile fields: always reflect the latest feed truth
                    title                    = EXCLUDED.title,
                    availability             = EXCLUDED.availability,
                    price                    = EXCLUDED.price,
                    currency                 = EXCLUDED.currency,
                    sale_price               = EXCLUDED.sale_price,
                    -- Enrichment fields: new value fills gaps, never erases previously-known data
                    description              = COALESCE(EXCLUDED.description, merchant_products.description),
                    link                     = COALESCE(EXCLUDED.link, merchant_products.link),
                    image_link               = COALESCE(EXCLUDED.image_link, merchant_products.image_link),
                    gtin                     = COALESCE(EXCLUDED.gtin, merchant_products.gtin),
                    mpn                      = COALESCE(EXCLUDED.mpn, merchant_products.mpn),
                    brand                    = COALESCE(EXCLUDED.brand, merchant_products.brand),
                    condition                = COALESCE(EXCLUDED.condition, merchant_products.condition),
                    is_adult                 = COALESCE(EXCLUDED.is_adult, merchant_products.is_adult),
                    google_product_category  = COALESCE(EXCLUDED.google_product_category, merchant_products.google_product_category),
                    product_type             = COALESCE(EXCLUDED.product_type, merchant_products.product_type),
                    item_group_id            = COALESCE(EXCLUDED.item_group_id, merchant_products.item_group_id),
                    -- Flat-object jsonb merge: new keys win, old keys absent from the new pull are preserved
                    product_detail_json      = COALESCE(merchant_products.product_detail_json, '{}'::jsonb)
                                                   || COALESCE(EXCLUDED.product_detail_json, '{}'::jsonb),
                    -- Recomputed every cycle by the filter/ranking pipeline
                    sell_rank                = EXCLUDED.sell_rank,
                    -- Stamp-once: existing value wins — first-seen seller is permanently preserved
                    seller_name              = COALESCE(merchant_products.seller_name,  EXCLUDED.seller_name),
                    seller_price             = COALESCE(merchant_products.seller_price, EXCLUDED.seller_price),
                    last_seen_at             = EXCLUDED.last_seen_at,
                    updated_at               = now()
                    -- Deliberately NOT updated: is_active, correlation_status, core_product_id, correlated_at
                """);

            // Enlisted in the transaction, and the cancellation token is now
            // honoured. The legacy call passed neither, so a cancelled promotion
            // kept running to completion against the server.
            await conn.ExecuteAsync(new CommandDefinition(
                sql.ToString(),
                parameters,
                transaction: tx,
                commandTimeout: 120,
                cancellationToken: ct));
        }

        await tx.CommitAsync(ct);

        logger.LogInformation("Promoted {Count} merchant product listings to PostgreSQL", listings.Count);
    }

    public async Task<IReadOnlyList<MerchantProductListing>> GetByCorrelationStatusAsync(
        CorrelationStatus correlationStatus, int limit = 500, CancellationToken ct = default)
    {
        const string sql = """
            SELECT *
            FROM   merchant_products
            WHERE  correlation_status = @CorrelationStatus
            ORDER  BY id
            LIMIT  @Limit
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var results = await conn.QueryAsync<MerchantProductListing>(sql, new { CorrelationStatus = (short)correlationStatus, Limit = limit });
        return results.ToList();
    }

    public async Task<MerchantProductListing?> GetByIdAsync(long id, CancellationToken ct = default)
    {
        const string sql = "SELECT * FROM merchant_products WHERE id = @Id";
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<MerchantProductListing>(sql, new { Id = id });
    }

    private sealed class CorrelationStatusRow
    {
        public string ExternalId { get; set; } = string.Empty;
        public CorrelationStatus CorrelationStatus { get; set; }
    }

    public async Task<IReadOnlyDictionary<string, CorrelationStatus>> GetCorrelationStatusesAsync(
        int merchantId, IReadOnlyCollection<string> externalIds, CancellationToken ct = default)
    {
        if (externalIds.Count == 0)
            return new Dictionary<string, CorrelationStatus>();

        const string sql = """
            SELECT external_id AS ExternalId, correlation_status AS CorrelationStatus
            FROM   merchant_products
            WHERE  merchant_id = @MerchantId AND external_id = ANY(@ExternalIds)
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var rows = await conn.QueryAsync<CorrelationStatusRow>(
            sql, new { MerchantId = merchantId, ExternalIds = externalIds.ToArray() });

        return rows.ToDictionary(r => r.ExternalId, r => r.CorrelationStatus);
    }

    public async Task SetCorrelationAsync(long id, CorrelationStatus correlationStatus, int? coreProductId, CancellationToken ct = default)
    {
        const string sql = """
            UPDATE merchant_products SET
                correlation_status = @CorrelationStatus,
                core_product_id    = @CoreProductId,
                correlated_at      = now()
            WHERE id = @Id
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, new { Id = id, CorrelationStatus = (short)correlationStatus, CoreProductId = coreProductId });
        logger.LogInformation("Listing {Id} correlation set to {Status} (core_product_id={CoreProductId})", id, correlationStatus, coreProductId);
    }

    public async Task SetActiveAsync(long id, bool isActive, CancellationToken ct = default)
    {
        const string sql = "UPDATE merchant_products SET is_active = @IsActive WHERE id = @Id";
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, new { Id = id, IsActive = isActive });
        logger.LogInformation("Listing {Id} manually set to is_active={IsActive}", id, isActive);
    }

    public async Task<IReadOnlyList<MerchantProductListing>> GetCorrelatedAfterAsync(
        DateTime afterUtc, int limit, CancellationToken ct = default)
    {
        const string sql = """
            SELECT id, merchant_id AS MerchantId, external_id AS ExternalId,
                   core_product_id AS CoreProductId, correlated_at AS CorrelatedAt
            FROM   merchant_products
            WHERE  core_product_id IS NOT NULL
              AND  correlated_at > @AfterUtc
            ORDER  BY correlated_at ASC
            LIMIT  @Limit
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var rows = await conn.QueryAsync<MerchantProductListing>(sql, new { AfterUtc = afterUtc, Limit = limit });
        return rows.ToList();
    }

    public async Task<IReadOnlyDictionary<(int MerchantId, string ExternalId), int>> GetCoreProductIdsAsync(
        IReadOnlyCollection<(int MerchantId, string ExternalId)> pairs, CancellationToken ct = default)
    {
        if (pairs.Count == 0)
            return new Dictionary<(int, string), int>();

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        // Wrap in an explicit transaction so the temp table survives across multiple
        // Dapper Execute calls (ON COMMIT DROP drops it at the end of this transaction,
        // not after each auto-committed statement).
        await using var tx = await conn.BeginTransactionAsync(ct);

        await conn.ExecuteAsync("""
            CREATE TEMP TABLE tmp_lookup (merchant_id INT, external_id TEXT) ON COMMIT DROP
            """, transaction: tx);

        foreach (var chunk in pairs.Chunk(500))
        {
            var insertSql = new StringBuilder("INSERT INTO tmp_lookup (merchant_id, external_id) VALUES ");
            var parameters = new DynamicParameters();
            for (var i = 0; i < chunk.Length; i++)
            {
                if (i > 0) insertSql.Append(',');
                insertSql.Append($"(@MId{i}, @EId{i})");
                parameters.Add($"MId{i}", chunk[i].MerchantId);
                parameters.Add($"EId{i}", chunk[i].ExternalId);
            }
            await conn.ExecuteAsync(insertSql.ToString(), parameters, transaction: tx);
        }

        var rows = await conn.QueryAsync<(int MerchantId, string ExternalId, int CoreProductId)>("""
            SELECT mp.merchant_id, mp.external_id, mp.core_product_id
            FROM   merchant_products mp
            JOIN   tmp_lookup t ON t.merchant_id = mp.merchant_id AND t.external_id = mp.external_id
            WHERE  mp.core_product_id IS NOT NULL
            """, transaction: tx);

        var result = rows.ToDictionary(r => (r.MerchantId, r.ExternalId), r => r.CoreProductId);

        await tx.CommitAsync(ct);
        return result;
    }
}
