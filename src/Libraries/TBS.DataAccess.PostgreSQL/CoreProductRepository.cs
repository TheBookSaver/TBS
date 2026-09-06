using TBS.DataModel.Models;
using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace TBS.DataAccess.PostgreSQL;

public class CoreProductRepository(
    IConfiguration configuration,
    ILogger<CoreProductRepository> logger) : ICoreProductRepository
{
    static CoreProductRepository() => PostgreSqlDataAccessInitializer.Ensure();

    private NpgsqlConnection CreateConnection() =>
        new(configuration.GetConnectionString("PostgreSQL"));

    public async Task<CoreProduct?> GetByBarcodeAsync(string barcode, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(barcode))
            return null;

        const string sql = "SELECT * FROM core_products WHERE barcode = @Barcode AND is_active = TRUE LIMIT 1";
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<CoreProduct>(sql, new { Barcode = barcode });
    }

    public async Task<IReadOnlyList<CoreProduct>> GetCandidatesAsync(
        string? brand, string? productType, int limit = 200, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(brand) && string.IsNullOrWhiteSpace(productType))
            return [];

        const string sql = """
            SELECT *
            FROM   core_products
            WHERE  is_active = TRUE
              AND  ((@Brand IS NOT NULL AND brand = @Brand)
                 OR (@ProductType IS NOT NULL AND product_type = @ProductType))
            LIMIT  @Limit
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var results = await conn.QueryAsync<CoreProduct>(sql, new { Brand = brand, ProductType = productType, Limit = limit });
        return results.ToList();
    }

    public async Task<IReadOnlyDictionary<string, CoreProduct>> GetByBarcodesAsync(
        IReadOnlyCollection<string> barcodes, CancellationToken ct = default)
    {
        if (barcodes.Count == 0)
            return new Dictionary<string, CoreProduct>();

        const string sql = """
            SELECT * FROM core_products
            WHERE  barcode = ANY(@Barcodes) AND is_active = TRUE
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var results = await conn.QueryAsync<CoreProduct>(sql, new { Barcodes = barcodes.ToArray() });
        return results.ToDictionary(c => c.Barcode);
    }

    public async Task<int> InsertAsync(CoreProduct product, CancellationToken ct = default)
    {
        // ON CONFLICT DO NOTHING handles concurrent inserts of the same barcode (race condition).
        // If the insert is skipped, fetch and return the existing CoreProduct's id.
        const string sql = """
            INSERT INTO core_products (name, barcode, brand, category, product_type, is_active)
            VALUES (@Name, @Barcode, @Brand, @Category, @ProductType, @IsActive)
            ON CONFLICT DO NOTHING
            RETURNING id
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var newId = await conn.QuerySingleOrDefaultAsync<int?>(sql, product);

        if (newId is not null)
        {
            logger.LogInformation("Inserted new core product {Id} ({Name})", newId.Value, product.Name);
            return newId.Value;
        }

        // Concurrent insert won the race for this barcode â€” use the existing CoreProduct.
        var existingId = await conn.QuerySingleAsync<int>(
            "SELECT id FROM core_products WHERE barcode = @Barcode",
            new { product.Barcode });
        logger.LogDebug(
            "CoreProduct with barcode {Barcode} already exists (id={Id}), using existing.",
            product.Barcode, existingId);
        return existingId;
    }

    public async Task<IReadOnlyList<CoreProduct>> GetAfterWatermarkAsync(
        DateTime after, int afterId = 0, int limit = 2000, CancellationToken ct = default)
    {
        // Keyset pagination on (updated_at, id) so batches within the same timestamp
        // are handled correctly without skipping or re-processing rows.
        const string sql = """
            SELECT id, name, barcode, brand, category, product_type, is_active, created_at, updated_at
            FROM   core_products
            WHERE  is_active = true
              AND  (updated_at > @After OR (updated_at = @After AND id > @AfterId))
            ORDER  BY updated_at, id
            LIMIT  @Limit
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var results = await conn.QueryAsync<CoreProduct>(sql, new { After = after, AfterId = afterId, Limit = limit });
        // Npgsql with legacy timestamp behaviour returns local DateTime; convert to UTC
        // so watermark comparisons are consistent regardless of the machine's timezone.
        foreach (var p in results)
        {
            p.UpdatedAt = p.UpdatedAt.ToUniversalTime();
            p.CreatedAt = p.CreatedAt.ToUniversalTime();
        }
        return results.ToList();
    }
}
