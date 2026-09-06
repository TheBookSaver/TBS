using Dapper;
using Microsoft.Extensions.Configuration;
using Npgsql;
using TBS.Workers;

namespace TBS.DataAccess.PostgreSQL;

/// <summary>
/// Durable keyset cursor storage, one row per watermark key.
///
/// The legacy table stored a bare <c>watermark_utc</c> with no tie-breaker,
/// which is the storage-level half of audit finding 2.2: even a service that
/// wanted to page correctly had nowhere to persist the id component of its
/// cursor. The table now carries <c>after_id</c> alongside the timestamp.
///
/// REQUIRES the migration change landing with TBS.Tools.Migrator: the
/// service_watermarks table needs an after_id column, and the seeded keys are
/// renamed from BHPriceCollector / BHCorrelationSync.CatchUp to their
/// TBS.Services.* equivalents. Renaming a watermark key resets that service's
/// position, which is intended here because the databases are being recreated.
/// </summary>
public class ServiceWatermarkRepository(IConfiguration configuration) : IWatermarkStore
{
    static ServiceWatermarkRepository() => PostgreSqlDataAccessInitializer.Ensure();

    private NpgsqlConnection CreateConnection() =>
        new(configuration.GetConnectionString("PostgreSQL"));

    public async Task<Watermark> GetAsync(string key, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        const string sql = """
            SELECT watermark_utc AS WatermarkUtc, after_id AS AfterId
            FROM   service_watermarks
            WHERE  service_name = @Key
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(cancellationToken);

        var row = await conn.QuerySingleOrDefaultAsync<WatermarkRow?>(
            new CommandDefinition(sql, new { Key = key }, cancellationToken: cancellationToken));

        if (row is null)
        {
            // An unknown key starts at the beginning, not at "now". Starting at
            // now would silently skip every row that already exists, which is
            // the kind of default that looks like it works.
            return Watermark.Start;
        }

        // Npgsql legacy timestamp mode returns the stored UTC value as
        // unspecified-kind. Re-attach Utc so comparisons against other UTC
        // values are unambiguous.
        var timestamp = DateTime.SpecifyKind(row.Value.WatermarkUtc.ToUniversalTime(), DateTimeKind.Utc);

        return new Watermark(timestamp, row.Value.AfterId);
    }

    public async Task SetAsync(string key, Watermark watermark, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        // The WHERE clause on the DO UPDATE enforces forward-only movement at
        // the storage layer.
        //
        // WatermarkProcessor already refuses to move a cursor backwards in
        // memory, but two instances of the same service racing would otherwise
        // let the slower one overwrite the faster one's position and replay
        // work. Making the store itself monotonic means correctness does not
        // depend on there being exactly one writer.
        const string sql = """
            INSERT INTO service_watermarks (service_name, watermark_utc, after_id)
            VALUES (@Key, @WatermarkUtc, @AfterId)
            ON CONFLICT (service_name) DO UPDATE
                SET watermark_utc = EXCLUDED.watermark_utc,
                    after_id      = EXCLUDED.after_id
            WHERE  EXCLUDED.watermark_utc >  service_watermarks.watermark_utc
               OR (EXCLUDED.watermark_utc =  service_watermarks.watermark_utc
                   AND EXCLUDED.after_id  >  service_watermarks.after_id)
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(cancellationToken);

        await conn.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                Key = key,
                WatermarkUtc = watermark.Timestamp,
                AfterId = watermark.AfterId,
            },
            cancellationToken: cancellationToken));
    }

    private readonly record struct WatermarkRow(DateTime WatermarkUtc, long AfterId);
}
