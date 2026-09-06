using System.Text.Json;
using TBS.DataModel.Models;
using Dapper;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace TBS.DataAccess.PostgreSQL;

public class CorrelationAlgorithmRepository(IConfiguration configuration) : ICorrelationAlgorithmRepository
{
    static CorrelationAlgorithmRepository() => PostgreSqlDataAccessInitializer.Ensure();
    private NpgsqlConnection CreateConnection() =>
        new(configuration.GetConnectionString("PostgreSQL"));

    public async Task<IReadOnlyList<CorrelationAlgorithmSettings>> GetEnabledAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT name, is_enabled, execution_order, settings_json::text AS settings_json
            FROM   correlation_algorithms
            WHERE  is_enabled = TRUE
            ORDER  BY execution_order ASC
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var rows = await conn.QueryAsync<AlgorithmRow>(sql);

        return rows.Select(r =>
        {
            var settings = string.IsNullOrWhiteSpace(r.SettingsJson)
                ? new CorrelationAlgorithmSettings()
                : JsonSerializer.Deserialize<CorrelationAlgorithmSettings>(
                    r.SettingsJson,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                  ?? new CorrelationAlgorithmSettings();

            settings.Name           = r.Name;
            settings.IsEnabled      = r.IsEnabled;
            settings.ExecutionOrder = r.ExecutionOrder;
            return settings;
        }).ToList();
    }

    private sealed class AlgorithmRow
    {
        public string Name           { get; init; } = string.Empty;
        public bool   IsEnabled      { get; init; }
        public int    ExecutionOrder { get; init; }
        public string SettingsJson   { get; init; } = "{}";
    }
}
