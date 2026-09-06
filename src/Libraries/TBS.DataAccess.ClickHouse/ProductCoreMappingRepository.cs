using TBS.DataModel.Models;
using ClickHouse.Client.Copy;
using Microsoft.Extensions.Logging;

namespace TBS.DataAccess.ClickHouse;

/// <summary>
/// Writes to thebooksaver.product_core_mapping in ClickHouse A (the datalake), allowing
/// TBS.Services.PriceCollector to JOIN against it when building price snapshots for ClickHouse B.
/// Owned by TBS.Services.CorrelationSync.
/// </summary>
public class ProductCoreMappingRepository(
    ClickHouseConnectionFactory connectionFactory,
    ILogger<ProductCoreMappingRepository> logger) : IProductCoreMappingRepository
{
    private static readonly string[] ColumnNames =
        ["merchant_id", "external_id", "core_product_id", "mapped_at"];

    public async Task InsertBatchAsync(IReadOnlyCollection<ProductCoreMapping> mappings, CancellationToken ct = default)
    {
        if (mappings.Count == 0)
            return;

        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(ct);

        using var bulkCopy = new ClickHouseBulkCopy(connection)
        {
            DestinationTableName = "thebooksaver.product_core_mapping",
            ColumnNames          = ColumnNames,
            BatchSize            = 10_000,
        };
        await bulkCopy.InitAsync();

        var rows = mappings.Select(m => new object?[]
        {
            m.MerchantId,
            m.ExternalId,
            (ulong)m.CoreProductId,
            m.MappedAt == default ? DateTime.UtcNow : m.MappedAt,
        });

        await bulkCopy.WriteToServerAsync(rows, ct);
        logger.LogInformation("Inserted {Count} mappings into thebooksaver.product_core_mapping", mappings.Count);
    }
}

