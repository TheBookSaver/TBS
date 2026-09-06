using TBS.DataModel.Models.Site;
using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace TBS.DataAccess.PostgreSQL;

public class SiteVersionRepository(
    IConfiguration configuration,
    ILogger<SiteVersionRepository> logger) : ISiteVersionRepository
{
    static SiteVersionRepository() => PostgreSqlDataAccessInitializer.Ensure();

    private NpgsqlConnection CreateConnection() =>
        new(configuration.GetConnectionString("PostgreSQL"));

    public async Task<IReadOnlyList<SiteVersion>> GetAllAsync(CancellationToken ct = default)
    {
        const string sql = "SELECT code, name, created_at FROM site_versions ORDER BY code";
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var siteVersions = await conn.QueryAsync<SiteVersion>(sql);
        return siteVersions.ToList();
    }

    public async Task InsertAsync(SiteVersion siteVersion, CancellationToken ct = default)
    {
        const string sql = "INSERT INTO site_versions (code, name) VALUES (@Code, @Name)";
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, siteVersion);
        logger.LogInformation("Inserted site version {Code}", siteVersion.Code);
    }

    public async Task UpdateAsync(SiteVersion siteVersion, CancellationToken ct = default)
    {
        const string sql = "UPDATE site_versions SET name = @Name WHERE code = @Code";
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, siteVersion);
        logger.LogInformation("Updated site version {Code}", siteVersion.Code);
    }

    public async Task DeleteAsync(string code, CancellationToken ct = default)
    {
        const string sql = "DELETE FROM site_versions WHERE code = @Code";
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, new { Code = code });
        logger.LogInformation("Deleted site version {Code}", code);
    }
}
