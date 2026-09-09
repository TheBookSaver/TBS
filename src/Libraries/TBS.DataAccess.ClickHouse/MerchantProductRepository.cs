using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using TBS.DataModel.Models.Product;
using TBS.Workers;
using ClickHouse.Client.ADO;
using ClickHouse.Client.Copy;
using ClickHouse.Client.Utility;
using Microsoft.Extensions.Logging;

namespace TBS.DataAccess.ClickHouse;

/// <summary>
/// ClickHouse-backed store for raw, per-merchant-feed product snapshots (see
/// Schema/merchant_products.sql). Uses ClickHouseBulkCopy for high-throughput ingestion since
/// feed runs can produce large batches; `id` is a MATERIALIZED column computed server-side from
/// (merchant_id, external_id) and is therefore never supplied on insert.
/// </summary>
public class MerchantProductRepository(
    ClickHouseConnectionFactory connectionFactory,
    ILogger<MerchantProductRepository> logger) : IMerchantProductRepository
{
    private static readonly string[] ColumnNames =
    [
        "merchant_id", "external_id", "title", "description", "link", "image_link",
        "availability", "price", "currency", "sale_price", "gtin", "mpn", "brand",
        "condition", "is_adult", "google_product_category", "product_type",
        "item_group_id", "product_detail_json", "sell_rank", "sub_merchant_count", "ingested_at",
    ];

    public async Task InsertBatchAsync(IReadOnlyCollection<MerchantProduct> products, CancellationToken ct = default)
    {
        if (products.Count == 0)
            return;

        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(ct);

        using var bulkCopy = new ClickHouseBulkCopy(connection)
        {
            DestinationTableName = "merchant_products",
            ColumnNames = ColumnNames,
            BatchSize = 10_000,
        };
        await bulkCopy.InitAsync();

        var rows = products.Select(p => new object?[]
        {
            p.MerchantId,
            p.ExternalId,
            p.Title,
            p.Description,
            p.Link,
            p.ImageLink,
            p.Availability,
            p.Price,
            p.Currency,
            p.SalePrice,
            p.Gtin,
            p.Mpn,
            p.Brand,
            p.Condition,
            p.IsAdult.HasValue ? (byte)(p.IsAdult.Value ? 1 : 0) : null,
            p.GoogleProductCategory,
            p.ProductType,
            p.ItemGroupId,
            p.ProductDetailJson,
            p.SellRank,
            p.SubMerchantCount,
            p.IngestedAt == default ? DateTime.UtcNow : p.IngestedAt,
        });

        await bulkCopy.WriteToServerAsync(rows, ct);
        logger.LogInformation("Inserted {Count} products into merchant_products", products.Count);
    }

    public async Task<IReadOnlyList<MerchantProduct>> GetByMerchantIdAsync(
        int merchantId, int limit = 1000, CancellationToken ct = default)
    {
        // Parameterised rather than interpolated. The legacy comment here argued
        // that typed ints carry no injection risk, which is true today but makes
        // the safety of the query depend on the caller's type rather than on the
        // query itself. Every ClickHouse query in this assembly now binds its
        // values, matching the PostgreSQL layer's standard.
        const string sql = """
            SELECT merchant_id, external_id, title, description, link, image_link,
                   availability, price, currency, sale_price, gtin, mpn, brand, condition,
                   is_adult, google_product_category, product_type, item_group_id,
                   product_detail_json, sell_rank, sub_merchant_count, ingested_at
            FROM   merchant_products
            WHERE  merchant_id = {merchantId:Int32}
            ORDER  BY ingested_at DESC
            LIMIT  {limit:UInt32}
            """;

        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(ct);

        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.AddParameter("merchantId", merchantId);
        command.AddParameter("limit", limit);

        var results = new List<MerchantProduct>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            results.Add(new MerchantProduct
            {
                MerchantId             = reader.GetInt32(0),
                ExternalId             = reader.GetString(1),
                Title                  = reader.GetString(2),
                Description            = reader.IsDBNull(3) ? null : reader.GetString(3),
                Link                   = reader.IsDBNull(4) ? null : reader.GetString(4),
                ImageLink              = reader.IsDBNull(5) ? null : reader.GetString(5),
                Availability           = reader.IsDBNull(6) ? null : reader.GetString(6),
                Price                  = reader.GetDecimal(7),
                Currency               = reader.GetString(8),
                SalePrice              = reader.IsDBNull(9) ? null : reader.GetDecimal(9),
                Gtin                   = reader.IsDBNull(10) ? null : reader.GetString(10),
                Mpn                    = reader.IsDBNull(11) ? null : reader.GetString(11),
                Brand                  = reader.IsDBNull(12) ? null : reader.GetString(12),
                Condition              = reader.IsDBNull(13) ? null : reader.GetString(13),
                IsAdult                = reader.IsDBNull(14) ? null : reader.GetByte(14) == 1,
                GoogleProductCategory  = reader.IsDBNull(15) ? null : reader.GetString(15),
                ProductType            = reader.IsDBNull(16) ? null : reader.GetString(16),
                ItemGroupId            = reader.IsDBNull(17) ? null : reader.GetString(17),
                ProductDetailJson      = reader.IsDBNull(18) ? null : reader.GetString(18),
                SellRank               = reader.GetInt32(19),
                SubMerchantCount       = reader.GetInt32(20),
                IngestedAt             = reader.GetDateTime(21),
            });
        }

        return results;
    }

    /// <summary>
    /// Ingestion scan. Ordered and paged on (mp.ingested_at, mp.id).
    /// </summary>
    public Task<WatermarkPage<MerchantProduct>> GetIngestedAfterAsync(
        Watermark cursor, int batchSize, CancellationToken ct = default)
    {
        // Not an interpolated string: the {name:Type} placeholders are
        // ClickHouse parameter syntax and must reach the server literally.
        const string sql = """
            SELECT mp.merchant_id, mp.external_id, mp.title, mp.description, mp.link, mp.image_link,
                   mp.availability, mp.price, mp.currency, mp.sale_price, mp.gtin, mp.mpn, mp.brand,
                   mp.condition, mp.is_adult, mp.google_product_category, mp.product_type,
                   mp.item_group_id, mp.product_detail_json, mp.sell_rank, mp.sub_merchant_count,
                   mp.ingested_at, pcm.core_product_id,
                   mp.id, mp.ingested_at AS ordering_ts
            FROM   merchant_products mp FINAL
            JOIN   thebooksaver.product_core_mapping pcm FINAL
                   ON pcm.merchant_id = mp.merchant_id AND pcm.external_id = mp.external_id
            WHERE  pcm.core_product_id > 0
              AND  ((mp.ingested_at >  {ts:DateTime64(3)})
                OR  (mp.ingested_at =  {ts:DateTime64(3)} AND mp.id > {afterId:UInt64}))
            ORDER  BY mp.ingested_at ASC, mp.id ASC
            LIMIT  {batchSize:UInt32}
            """;

        return ExecuteWatermarkQueryAsync(sql, cursor, batchSize, ct);
    }

    /// <summary>
    /// Correlation scan: products whose mapping was added or updated after the
    /// cursor. Ordered and paged on (pcm.mapped_at, mp.id).
    ///
    /// Note that the cursor advances on <c>mapped_at</c>, the same column the
    /// query filters and orders by. The legacy implementation ordered by
    /// mapped_at but advanced its watermark using ingested_at, so for a product
    /// ingested long ago and correlated today the cursor moved backwards and the
    /// scan re-emitted the same rows indefinitely. See docs/audit-findings.md
    /// section 2.1.
    /// </summary>
    public Task<WatermarkPage<MerchantProduct>> GetCorrelatedAfterAsync(
        Watermark cursor, int batchSize, CancellationToken ct = default)
    {
        const string sql = """
            SELECT mp.merchant_id, mp.external_id, mp.title, mp.description, mp.link, mp.image_link,
                   mp.availability, mp.price, mp.currency, mp.sale_price, mp.gtin, mp.mpn, mp.brand,
                   mp.condition, mp.is_adult, mp.google_product_category, mp.product_type,
                   mp.item_group_id, mp.product_detail_json, mp.sell_rank, mp.sub_merchant_count,
                   mp.ingested_at, pcm.core_product_id,
                   mp.id, pcm.mapped_at AS ordering_ts
            FROM   merchant_products mp FINAL
            JOIN   thebooksaver.product_core_mapping pcm FINAL
                   ON pcm.merchant_id = mp.merchant_id AND pcm.external_id = mp.external_id
            WHERE  pcm.core_product_id > 0
              AND  ((pcm.mapped_at >  {ts:DateTime64(3)})
                OR  (pcm.mapped_at =  {ts:DateTime64(3)} AND mp.id > {afterId:UInt64}))
            ORDER  BY pcm.mapped_at ASC, mp.id ASC
            LIMIT  {batchSize:UInt32}
            """;

        return ExecuteWatermarkQueryAsync(sql, cursor, batchSize, ct);
    }

    /// <summary>
    /// Streams every product for a merchant in keyset-paged batches.
    ///
    /// This replaces the legacy pattern of calling GetByMerchantIdAsync with a
    /// 50,000-row limit and processing whatever came back. A merchant with more
    /// products than the limit had the remainder silently ignored on every
    /// cycle, with no warning and no record of what was skipped. See
    /// docs/audit-findings.md section 2.4.
    ///
    /// Unlike the watermark scans this cursor is not persisted: the caller
    /// re-evaluates the full catalogue each cycle, so paging state is only
    /// needed for the duration of the walk.
    /// </summary>
    public async IAsyncEnumerable<IReadOnlyList<MerchantProduct>> StreamByMerchantAsync(
        int merchantId,
        int batchSize,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(batchSize, 1);

        // Ordered ascending by (ingested_at, id) rather than the descending
        // order GetByMerchantIdAsync uses, because a keyset walk has to move in
        // a stable direction. Not an interpolated string: {name:Type} is
        // ClickHouse parameter syntax.
        const string sql = """
            SELECT merchant_id, external_id, title, description, link, image_link,
                   availability, price, currency, sale_price, gtin, mpn, brand, condition,
                   is_adult, google_product_category, product_type, item_group_id,
                   product_detail_json, sell_rank, sub_merchant_count, ingested_at,
                   toInt64(0) AS core_product_id,
                   id, ingested_at AS ordering_ts
            FROM   merchant_products FINAL
            WHERE  merchant_id = {merchantId:Int32}
              AND  ((ingested_at >  {ts:DateTime64(3)})
                OR  (ingested_at =  {ts:DateTime64(3)} AND id > {afterId:UInt64}))
            ORDER  BY ingested_at ASC, id ASC
            LIMIT  {batchSize:UInt32}
            """;

        var cursor = Watermark.Start;

        while (true)
        {
            ct.ThrowIfCancellationRequested();

            var page = await ExecuteWatermarkQueryAsync(sql, cursor, batchSize, ct, merchantId);
            if (page.Count == 0)
            {
                yield break;
            }

            yield return page.Items;

            // Defensive: a cursor that failed to advance would loop forever.
            if (!cursor.IsBehind(page.Cursor))
            {
                yield break;
            }

            cursor = page.Cursor;

            if (page.Count < batchSize)
            {
                yield break;
            }
        }
    }

    /// <summary>
    /// Runs a keyset watermark query and returns the page together with the
    /// cursor positioned after its last row.
    ///
    /// The cursor is folded from the query's own <c>ordering_ts</c> column, so
    /// it can never be derived from a different column than the one the query
    /// ordered by.
    /// </summary>
    private async Task<WatermarkPage<MerchantProduct>> ExecuteWatermarkQueryAsync(
        string sql, Watermark cursor, int batchSize, CancellationToken ct, int? merchantId = null)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(ct);

        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.AddParameter("ts", cursor.Timestamp);
        command.AddParameter("afterId", (ulong)cursor.AfterId);
        command.AddParameter("batchSize", batchSize);

        if (merchantId is not null)
        {
            command.AddParameter("merchantId", merchantId.Value);
        }

        var results = new List<MerchantProduct>();
        var next = cursor;

        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            results.Add(ReadProduct(reader));

            var id = unchecked((long)reader.GetFieldValue<ulong>(23));
            // ClickHouse DateTime64 comes back unspecified-kind; tag it UTC so
            // cursor comparisons are unambiguous.
            var orderingTs = DateTime.SpecifyKind(reader.GetDateTime(24), DateTimeKind.Utc);

            next = next.Advance(orderingTs, id);
        }

        return new WatermarkPage<MerchantProduct>(results, next);
    }

    /// <summary>
    /// Materialises the 23 base columns shared by every product query. Column
    /// indexes are positional, so any change to a SELECT list must be mirrored
    /// here.
    /// </summary>
    private static MerchantProduct ReadProduct(System.Data.Common.DbDataReader reader) =>
        new()
        {
                MerchantId            = reader.GetInt32(0),
                ExternalId            = reader.GetString(1),
                Title                 = reader.GetString(2),
                Description           = reader.IsDBNull(3)  ? null : reader.GetString(3),
                Link                  = reader.IsDBNull(4)  ? null : reader.GetString(4),
                ImageLink             = reader.IsDBNull(5)  ? null : reader.GetString(5),
                Availability          = reader.IsDBNull(6)  ? null : reader.GetString(6),
                Price                 = reader.GetDecimal(7),
                Currency              = reader.GetString(8),
                SalePrice             = reader.IsDBNull(9)  ? null : reader.GetDecimal(9),
                Gtin                  = reader.IsDBNull(10) ? null : reader.GetString(10),
                Mpn                   = reader.IsDBNull(11) ? null : reader.GetString(11),
                Brand                 = reader.IsDBNull(12) ? null : reader.GetString(12),
                Condition             = reader.IsDBNull(13) ? null : reader.GetString(13),
                IsAdult               = reader.IsDBNull(14) ? null : reader.GetByte(14) == 1,
                GoogleProductCategory = reader.IsDBNull(15) ? null : reader.GetString(15),
                ProductType           = reader.IsDBNull(16) ? null : reader.GetString(16),
                ItemGroupId           = reader.IsDBNull(17) ? null : reader.GetString(17),
                ProductDetailJson     = reader.IsDBNull(18) ? null : reader.GetString(18),
                SellRank              = reader.GetInt32(19),
                SubMerchantCount      = reader.GetInt32(20),
                            IngestedAt            = reader.GetDateTime(21),
                            // product_core_mapping.core_product_id is Int64 (see
                            // docker/sql/clickhouse-a/01-schema.sql). Unboxing it as
                            // ulong threw InvalidCastException on every row, killing
                            // LakeProcessor's promotion cycle outright — boxed values
                            // can only be unboxed to their exact type. The UInt64
                            // assumption most likely came from the neighbouring
                            // materialised `id UInt64` column. Convert rather than
                            // cast, so either signedness is tolerated.
                            CoreProductId         = reader.IsDBNull(22) ? 0L : Convert.ToInt64(reader.GetValue(22)),
                        };
                }
