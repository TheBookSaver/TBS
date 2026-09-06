using System.Threading;
using System.Threading.Tasks;
using TBS.DataModel.Settings;
using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace TBS.DataAccess.PostgreSQL;

public class CorrelationSettingsRepository(
    IConfiguration configuration,
    ILogger<CorrelationSettingsRepository> logger) : ICorrelationSettingsRepository
{
    static CorrelationSettingsRepository() => PostgreSqlDataAccessInitializer.Ensure();

    private NpgsqlConnection CreateConnection() =>
        new(configuration.GetConnectionString("PostgreSQL"));

    public async Task<CorrelationSettings> GetGlobalAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT correlation_auto_threshold, new_core_product_threshold, candidate_auto_promote_merchant_count
            FROM   correlation_settings
            LIMIT  1
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var row = await conn.QuerySingleAsync<CorrelationSettingsRow>(sql);
        return new CorrelationSettings
        {
            CorrelationAutoThreshold = row.CorrelationAutoThreshold,
            NewCoreProductThreshold = row.NewCoreProductThreshold,
            CandidateAutoPromoteMerchantCount = row.CandidateAutoPromoteMerchantCount,
        };
    }

    public async Task<CorrelationSettingsOverride?> GetByMerchantIdAsync(int merchantId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT correlation_auto_threshold, new_core_product_threshold, candidate_auto_promote_merchant_count
            FROM   merchant_correlation_settings
            WHERE  merchant_id = @MerchantId
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var row = await conn.QuerySingleOrDefaultAsync<CorrelationSettingsOverrideRow>(sql, new { MerchantId = merchantId });
        return row is null ? null : ToOverride(row);
    }

    public async Task<CorrelationSettingsOverride?> GetByMerchantFeedIdAsync(int merchantFeedId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT correlation_auto_threshold, new_core_product_threshold, candidate_auto_promote_merchant_count
            FROM   merchant_feed_correlation_settings
            WHERE  merchant_feed_id = @MerchantFeedId
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var row = await conn.QuerySingleOrDefaultAsync<CorrelationSettingsOverrideRow>(sql, new { MerchantFeedId = merchantFeedId });
        return row is null ? null : ToOverride(row);
    }

    public async Task UpsertGlobalAsync(CorrelationSettings settings, CancellationToken ct = default)
    {
        const string sql = """
            UPDATE correlation_settings SET
                correlation_auto_threshold            = @CorrelationAutoThreshold,
                new_core_product_threshold            = @NewCoreProductThreshold,
                candidate_auto_promote_merchant_count = @CandidateAutoPromoteMerchantCount
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, new
        {
            settings.CorrelationAutoThreshold,
            settings.NewCoreProductThreshold,
            settings.CandidateAutoPromoteMerchantCount,
        });
        logger.LogInformation("Updated global correlation_settings");
    }

    public async Task UpsertMerchantOverrideAsync(int merchantId, CorrelationSettingsOverride settings, CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO merchant_correlation_settings
                (merchant_id, correlation_auto_threshold, new_core_product_threshold, candidate_auto_promote_merchant_count)
            VALUES
                (@MerchantId, @CorrelationAutoThreshold, @NewCoreProductThreshold, @CandidateAutoPromoteMerchantCount)
            ON CONFLICT (merchant_id) DO UPDATE SET
                correlation_auto_threshold            = EXCLUDED.correlation_auto_threshold,
                new_core_product_threshold            = EXCLUDED.new_core_product_threshold,
                candidate_auto_promote_merchant_count = EXCLUDED.candidate_auto_promote_merchant_count
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, new
        {
            MerchantId = merchantId,
            settings.CorrelationAutoThreshold,
            settings.NewCoreProductThreshold,
            settings.CandidateAutoPromoteMerchantCount,
        });
        logger.LogInformation("Upserted merchant correlation override for merchant {MerchantId}", merchantId);
    }

    public async Task UpsertMerchantFeedOverrideAsync(int merchantFeedId, CorrelationSettingsOverride settings, CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO merchant_feed_correlation_settings
                (merchant_feed_id, correlation_auto_threshold, new_core_product_threshold, candidate_auto_promote_merchant_count)
            VALUES
                (@MerchantFeedId, @CorrelationAutoThreshold, @NewCoreProductThreshold, @CandidateAutoPromoteMerchantCount)
            ON CONFLICT (merchant_feed_id) DO UPDATE SET
                correlation_auto_threshold            = EXCLUDED.correlation_auto_threshold,
                new_core_product_threshold            = EXCLUDED.new_core_product_threshold,
                candidate_auto_promote_merchant_count = EXCLUDED.candidate_auto_promote_merchant_count
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, new
        {
            MerchantFeedId = merchantFeedId,
            settings.CorrelationAutoThreshold,
            settings.NewCoreProductThreshold,
            settings.CandidateAutoPromoteMerchantCount,
        });
        logger.LogInformation("Upserted merchant feed correlation override for merchant feed {MerchantFeedId}", merchantFeedId);
    }

    private static CorrelationSettingsOverride ToOverride(CorrelationSettingsOverrideRow row) => new()
    {
        CorrelationAutoThreshold = row.CorrelationAutoThreshold,
        NewCoreProductThreshold = row.NewCoreProductThreshold,
        CandidateAutoPromoteMerchantCount = row.CandidateAutoPromoteMerchantCount,
    };

    private class CorrelationSettingsRow
    {
        public double CorrelationAutoThreshold { get; set; }
        public double NewCoreProductThreshold { get; set; }
        public int CandidateAutoPromoteMerchantCount { get; set; }
    }

    private class CorrelationSettingsOverrideRow
    {
        public double? CorrelationAutoThreshold { get; set; }
        public double? NewCoreProductThreshold { get; set; }
        public int? CandidateAutoPromoteMerchantCount { get; set; }
    }
}
