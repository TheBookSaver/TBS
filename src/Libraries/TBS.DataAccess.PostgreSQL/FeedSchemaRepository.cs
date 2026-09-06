using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TBS.DataModel.Models.Merchant;
using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace TBS.DataAccess.PostgreSQL;

public class FeedSchemaRepository(
    IConfiguration configuration,
    ILogger<FeedSchemaRepository> logger) : IFeedSchemaRepository
{
    static FeedSchemaRepository() => PostgreSqlDataAccessInitializer.Ensure();

    private NpgsqlConnection CreateConnection() =>
        new(configuration.GetConnectionString("PostgreSQL"));

    public async Task<IReadOnlyList<FeedSchema>> GetAllAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT id, name, format, description, field_mappings::text AS field_mappings_json,
                   is_built_in, created_at, updated_at
            FROM   feed_schemas
            ORDER  BY name
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var schemas = await conn.QueryAsync<FeedSchema>(sql);
        return schemas.ToList();
    }

    public async Task<FeedSchema?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        const string sql = """
            SELECT id, name, format, description, field_mappings::text AS field_mappings_json,
                   is_built_in, created_at, updated_at
            FROM   feed_schemas
            WHERE  id = @Id
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<FeedSchema>(sql, new { Id = id });
    }

    public async Task<IReadOnlyList<FeedSchema>> GetByFormatAsync(string format, CancellationToken ct = default)
    {
        const string sql = """
            SELECT id, name, format, description, field_mappings::text AS field_mappings_json,
                   is_built_in, created_at, updated_at
            FROM   feed_schemas
            WHERE  format = @Format
            ORDER  BY name
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var schemas = await conn.QueryAsync<FeedSchema>(sql, new { Format = format });
        return schemas.ToList();
    }

    public async Task<int> InsertAsync(FeedSchema schema, CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO feed_schemas
                (name, format, description, field_mappings, is_built_in)
            VALUES
                (@Name, @Format, @Description, @FieldMappingsJson::jsonb, @IsBuiltIn)
            RETURNING id
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var newId = await conn.ExecuteScalarAsync<int>(sql, schema);
        logger.LogInformation("Inserted feed schema {Id} ({Name})", newId, schema.Name);
        return newId;
    }

    public async Task UpdateAsync(FeedSchema schema, CancellationToken ct = default)
    {
        const string sql = """
            UPDATE feed_schemas SET
                name        = @Name,
                format      = @Format,
                description = @Description,
                field_mappings = @FieldMappingsJson::jsonb
            WHERE id = @Id
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, schema);
        logger.LogInformation("Updated feed schema {Id}", schema.Id);
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        const string sql = "DELETE FROM feed_schemas WHERE id = @Id";
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, new { Id = id });
        logger.LogInformation("Deleted feed schema {Id}", id);
    }
}
