using TBS.DataModel.Models;
using ClickHouse.Client.Copy;
using ClickHouse.Client.Utility;
using Microsoft.Extensions.Logging;

namespace TBS.DataAccess.ClickHouse;

public class ClickEventRepository(
    ClickHouseConnectionFactory connectionFactory,
    ILogger<ClickEventRepository> logger) : IClickEventRepository
{
    private static readonly string[] ColumnNames =
    [
        "click_id", "core_product_id", "merchant_id", "external_id",
        "price_shown", "currency", "clicked_at",
        "session_id", "user_agent", "referrer", "ip_hash",
    ];

    public async Task InsertAsync(ClickEvent clickEvent, CancellationToken ct = default)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(ct);

        using var bulkCopy = new ClickHouseBulkCopy(connection)
        {
            DestinationTableName = "thebooksaver_rt.click_events",
            ColumnNames          = ColumnNames,
            BatchSize            = 1,
        };
        await bulkCopy.InitAsync();

        object?[][] rows =
        [
            [
                clickEvent.ClickId,
                clickEvent.CoreProductId,
                clickEvent.MerchantId,
                clickEvent.ExternalId,
                clickEvent.PriceShown,
                clickEvent.Currency,
                clickEvent.ClickedAt == default ? DateTime.UtcNow : clickEvent.ClickedAt,
                clickEvent.SessionId ?? string.Empty,
                clickEvent.UserAgent ?? string.Empty,
                clickEvent.Referrer  ?? string.Empty,
                clickEvent.IpHash    ?? string.Empty,
            ],
        ];

        await bulkCopy.WriteToServerAsync(rows, ct);

        logger.LogDebug(
            "Click {ClickId}: product={CoreProductId} merchant={MerchantId} price={Price}",
            clickEvent.ClickId, clickEvent.CoreProductId, clickEvent.MerchantId, clickEvent.PriceShown);
    }

    public async Task<MerchantOffer?> GetOfferAsync(
        long coreProductId, int merchantId, CancellationToken ct = default)
    {
        // Most recent snapshot for this product/merchant pair. The ORDER BY key on
        // price_entries is (core_product_id, merchant_id, ...), so this is a point lookup.
        //
        // Not an interpolated string: the {name:Type} placeholders are ClickHouse
        // parameter syntax and must reach the server literally.
        const string sql = """
            SELECT external_id, merchant_url, price, currency
            FROM   thebooksaver_rt.price_entries
            WHERE  core_product_id = {coreProductId:Int64}
              AND  merchant_id     = {merchantId:Int32}
            ORDER  BY recorded_at DESC
            LIMIT  1
            """;

        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(ct);

        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.AddParameter("coreProductId", coreProductId);
        command.AddParameter("merchantId", merchantId);

        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
            return null;

        return new MerchantOffer(
            MerchantId:  merchantId,
            ExternalId:  reader.IsDBNull(0) ? string.Empty : reader.GetString(0),
            MerchantUrl: reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
            Price:       reader.GetDecimal(2),
            Currency:    reader.IsDBNull(3) ? string.Empty : reader.GetString(3));
    }
}
