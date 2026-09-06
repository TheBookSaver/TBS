using Microsoft.Extensions.Configuration;
using Npgsql;

namespace TBS.DataAccess.PostgreSQL;

public class PostgresConnectionFactory
{
    private readonly string _connectionString;

    public PostgresConnectionFactory(IConfiguration config)
    {
        _connectionString = config.GetConnectionString("PostgreSQL")
            ?? throw new InvalidOperationException("Connection string 'PostgreSQL' not found.");
    }

    public NpgsqlConnection CreateConnection() => new(_connectionString);

    /// <summary>
    /// Opens a high-performance PostgreSQL COPY binary importer.
    /// Use for bulk inserts â€” orders of magnitude faster than individual INSERT statements.
    /// Example copyCommand: "COPY merchant_products (id, name, price) FROM STDIN (FORMAT BINARY)"
    /// </summary>
    public async Task<NpgsqlBinaryImporter> BeginBinaryImportAsync(
        NpgsqlConnection conn, string copyCommand, CancellationToken ct = default)
    {
        if (conn.State != System.Data.ConnectionState.Open)
            await conn.OpenAsync(ct);
        return await conn.BeginBinaryImportAsync(copyCommand, ct);
    }
}