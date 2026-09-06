using System.Threading;
using System.Threading.Tasks;
using Dapper;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace TBS.DataAccess.PostgreSQL;

public class ServiceWatermarkRepository(IConfiguration configuration) : IServiceWatermarkRepository
{
    static ServiceWatermarkRepository() => PostgreSqlDataAccessInitializer.Ensure();
    private NpgsqlConnection CreateConnection() =>
        new(configuration.GetConnectionString("PostgreSQL"));

    public async Task<DateTime> GetAsync(string serviceName, CancellationToken ct = default)
    {
        const string sql = """
            SELECT watermark_utc FROM service_watermarks WHERE service_name = @ServiceName
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var result = await conn.QuerySingleOrDefaultAsync<DateTime?>(sql, new { ServiceName = serviceName });
        // Npgsql legacy mode returns the stored UTC value as unspecified-kind DateTime.
        // Re-attach Utc kind so comparisons against other UTC datetimes work correctly.
        if (result is null) return DateTime.UnixEpoch;
        return DateTime.SpecifyKind(result.Value.ToUniversalTime(), DateTimeKind.Utc);
    }

    public async Task SetAsync(string serviceName, DateTime watermarkUtc, CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO service_watermarks (service_name, watermark_utc)
            VALUES (@ServiceName, @WatermarkUtc)
            ON CONFLICT (service_name) DO UPDATE SET watermark_utc = EXCLUDED.watermark_utc
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, new { ServiceName = serviceName, WatermarkUtc = watermarkUtc });
    }
}
