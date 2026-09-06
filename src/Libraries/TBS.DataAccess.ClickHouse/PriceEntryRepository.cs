using TBS.DataModel.Models;
using TBS.Workers;
using ClickHouse.Client.ADO;
using ClickHouse.Client.Copy;
using ClickHouse.Client.Utility;
using Microsoft.Extensions.Logging;

namespace TBS.DataAccess.ClickHouse;

public class PriceEntryRepository(
    ClickHouseConnectionFactory connectionFactory,
    ILogger<PriceEntryRepository> logger) : IPriceEntryRepository
{
    private static readonly string[] ColumnNames =
        ["merchant_id", "external_id", "seller_name", "core_product_id", "price", "currency", "recorded_at", "merchant_url"];

    public async Task InsertBatchAsync(IReadOnlyCollection<PriceEntry> entries, CancellationToken ct = default)
    {
        if (entries.Count == 0)
            return;

        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(ct);

        using var bulkCopy = new ClickHouseBulkCopy(connection)
        {
            DestinationTableName = "thebooksaver_rt.price_entries",
            ColumnNames          = ColumnNames,
            BatchSize            = 10_000,
        };
        await bulkCopy.InitAsync();

        var rows = entries.Select(e => new object?[]
        {
            e.MerchantId,
            e.ExternalId,
            e.SellerName ?? string.Empty,
            e.CoreProductId,
            e.Price,
            e.Currency,
            e.RecordedAt == default ? DateTime.UtcNow : e.RecordedAt,
            e.MerchantUrl ?? string.Empty,
        });

        await bulkCopy.WriteToServerAsync(rows, ct);
        logger.LogInformation("Inserted {Count} price entries into thebooksaver_rt.price_entries", entries.Count);
    }

    public async Task<WatermarkPage<ProductMinPrice>> GetMinPricesChangedAfterAsync(
        Watermark cursor, int batchSize = 2000, CancellationToken ct = default)
    {
        // The inner SELECT narrows to products that saw a new observation, then the outer
        // aggregate recomputes the true minimum across *all* their offers — the cheapest
        // price can change because another merchant's older offer is now lowest.
        //
        // Keyset pagination on (recorded_at, id) rather than OFFSET, so paging stays
        // correct and cheap as the table grows.
        // Not an interpolated string: the {name:Type} placeholders are ClickHouse
        // parameter syntax and must reach the server literally.
        const string sql = """
            SELECT
                toInt32(core_product_id) AS id,
                min(price)               AS min_price,
                max(recorded_at)         AS recorded_at
            FROM thebooksaver_rt.price_entries
            WHERE core_product_id > 0
              AND core_product_id IN (
                    SELECT DISTINCT core_product_id
                    FROM thebooksaver_rt.price_entries
                    WHERE recorded_at > {ts:DateTime64(3)}
                  )
            GROUP BY core_product_id
            HAVING (recorded_at >  {ts:DateTime64(3)})
                OR (recorded_at =  {ts:DateTime64(3)} AND id > {afterId:Int32})
            ORDER BY recorded_at ASC, id ASC
            LIMIT {batchSize:UInt32}
            """;

        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(ct);

        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.AddParameter("ts", cursor.Timestamp);
        command.AddParameter("afterId", (int)cursor.AfterId);
        command.AddParameter("batchSize", batchSize);

        var results = new List<ProductMinPrice>();
        var next = cursor;

        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var row = new ProductMinPrice
            {
                Id         = reader.GetInt32(0),
                MinPrice   = reader.GetDecimal(1),
                // ClickHouse DateTime64 comes back as unspecified-kind; tag it UTC so
                // watermark comparisons downstream are unambiguous.
                RecordedAt = DateTime.SpecifyKind(reader.GetDateTime(2), DateTimeKind.Utc),
            };

            results.Add(row);
            next = next.Advance(row.RecordedAt, row.Id);
        }

        return new WatermarkPage<ProductMinPrice>(results, next);
    }
}
