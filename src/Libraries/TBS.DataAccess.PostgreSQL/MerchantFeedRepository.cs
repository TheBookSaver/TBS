using TBS.DataModel.Models.Merchant;
using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace TBS.DataAccess.PostgreSQL;

public class MerchantFeedRepository(
    IConfiguration configuration,
    ILogger<MerchantFeedRepository> logger) : IMerchantFeedRepository
{
    static MerchantFeedRepository() => PostgreSqlDataAccessInitializer.Ensure();
    private NpgsqlConnection CreateConnection() =>
        new(configuration.GetConnectionString("PostgreSQL"));

    public async Task<IReadOnlyList<MerchantFeed>> GetAllFeedsAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT id, merchant_id, name, base_url, original_url, format, provider_type, schema_id, is_active,
                   settings::text AS settings_json, paging_param_name, paging_start_value,
                   page_delay_ms, error_cooldown_ms, max_retries, max_pages,
                   created_at, updated_at
            FROM   merchant_feeds
            ORDER  BY merchant_id, id
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var feeds = await conn.QueryAsync<MerchantFeed>(sql);
        return feeds.ToList();
    }

    public async Task<IReadOnlyList<MerchantFeed>> GetByMerchantIdAsync(int merchantId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT id, merchant_id, name, base_url, original_url, format, provider_type, schema_id, is_active,
                   settings::text AS settings_json, paging_param_name, paging_start_value,
                   page_delay_ms, error_cooldown_ms, max_retries, max_pages,
                   created_at, updated_at
            FROM   merchant_feeds
            WHERE  merchant_id = @MerchantId
            ORDER  BY id
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var feeds = await conn.QueryAsync<MerchantFeed>(sql, new { MerchantId = merchantId });
        return feeds.ToList();
    }

    public async Task<int> InsertAsync(MerchantFeed feed, CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO merchant_feeds
                (merchant_id, name, base_url, original_url, format, provider_type, schema_id, is_active, settings,
                 paging_param_name, paging_start_value, page_delay_ms, error_cooldown_ms, max_retries, max_pages)
            VALUES
                (@MerchantId, @Name, @BaseUrl, @OriginalUrl, @Format, @ProviderType, @SchemaId, @IsActive, @SettingsJson::jsonb,
                 @PagingParamName, @PagingStartValue, @PageDelayMs, @ErrorCooldownMs, @MaxRetries, @MaxPages)
            RETURNING id
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var newId = await conn.ExecuteScalarAsync<int>(sql, feed);
        logger.LogInformation("Inserted feed {Id} for merchant {MerchantId}", newId, feed.MerchantId);
        return newId;
    }

    public async Task UpdateAsync(MerchantFeed feed, CancellationToken ct = default)
    {
        const string sql = """
            UPDATE merchant_feeds SET
                name               = @Name,
                base_url           = @BaseUrl,
                original_url       = @OriginalUrl,
                format             = @Format,
                provider_type      = @ProviderType,
                schema_id          = @SchemaId,
                is_active          = @IsActive,
                settings           = @SettingsJson::jsonb,
                paging_param_name  = @PagingParamName,
                paging_start_value = @PagingStartValue,
                page_delay_ms      = @PageDelayMs,
                error_cooldown_ms  = @ErrorCooldownMs,
                max_retries        = @MaxRetries,
                max_pages          = @MaxPages
            WHERE id = @Id
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, feed);
        logger.LogInformation("Updated feed {Id}", feed.Id);
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        const string sql = "DELETE FROM merchant_feeds WHERE id = @Id";
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, new { Id = id });
        logger.LogInformation("Deleted feed {Id}", id);
    }
}
