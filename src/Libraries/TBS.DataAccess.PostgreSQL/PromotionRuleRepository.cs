using TBS.DataModel.Models.Rules;
using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace TBS.DataAccess.PostgreSQL;

public class PromotionRuleRepository(
    IConfiguration configuration,
    ILogger<PromotionRuleRepository> logger) : IPromotionRuleRepository
{
    static PromotionRuleRepository() => PostgreSqlDataAccessInitializer.Ensure();

    private NpgsqlConnection CreateConnection() =>
        new(configuration.GetConnectionString("PostgreSQL"));

    private const string SelectColumns = """
        id, name, kind, include, text_value, numeric_value, is_active, created_at, updated_at
        """;

    public async Task<List<PromotionRule>> GetAllAsync(CancellationToken ct = default)
    {
        var sql = $"SELECT {SelectColumns} FROM promotion_rules ORDER BY id";

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var rows = await conn.QueryAsync<PromotionRuleRow>(sql);
        return rows.Select(ToModel).ToList();
    }

    public async Task<PromotionRule?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var sql = $"SELECT {SelectColumns} FROM promotion_rules WHERE id = @Id";

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var row = await conn.QuerySingleOrDefaultAsync<PromotionRuleRow>(sql, new { Id = id });
        return row is null ? null : ToModel(row);
    }

    public async Task<List<PromotionRule>> GetGeneralRulesAsync(CancellationToken ct = default)
    {
        var sql = $"""
            SELECT {SelectColumns}
            FROM   promotion_rules r
            WHERE  r.is_active
              AND  NOT EXISTS (SELECT 1 FROM promotion_rule_merchant_assignments a WHERE a.promotion_rule_id = r.id)
              AND  NOT EXISTS (SELECT 1 FROM promotion_rule_merchant_feed_assignments a WHERE a.promotion_rule_id = r.id)
            ORDER BY r.id
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var rows = await conn.QueryAsync<PromotionRuleRow>(sql);
        return rows.Select(ToModel).ToList();
    }

    public async Task<List<PromotionRule>> GetByMerchantIdAsync(int merchantId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT r.id, r.name, r.kind, r.include, r.text_value, r.numeric_value, r.is_active, r.created_at, r.updated_at
            FROM   promotion_rules r
            JOIN   promotion_rule_merchant_assignments a ON a.promotion_rule_id = r.id
            WHERE  r.is_active AND a.merchant_id = @MerchantId
            ORDER BY r.id
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var rows = await conn.QueryAsync<PromotionRuleRow>(sql, new { MerchantId = merchantId });
        return rows.Select(ToModel).ToList();
    }

    public async Task<List<PromotionRule>> GetByMerchantFeedIdAsync(int merchantFeedId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT r.id, r.name, r.kind, r.include, r.text_value, r.numeric_value, r.is_active, r.created_at, r.updated_at
            FROM   promotion_rules r
            JOIN   promotion_rule_merchant_feed_assignments a ON a.promotion_rule_id = r.id
            WHERE  r.is_active AND a.merchant_feed_id = @MerchantFeedId
            ORDER BY r.id
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var rows = await conn.QueryAsync<PromotionRuleRow>(sql, new { MerchantFeedId = merchantFeedId });
        return rows.Select(ToModel).ToList();
    }

    public async Task<int> InsertAsync(PromotionRule rule, CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO promotion_rules (name, kind, include, text_value, numeric_value, is_active)
            VALUES (@Name, @Kind, @Include, @TextValue, @NumericValue, @IsActive)
            RETURNING id
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var id = await conn.QuerySingleAsync<int>(sql, new
        {
            rule.Name,
            Kind = rule.Kind.ToString(),
            rule.Include,
            rule.TextValue,
            rule.NumericValue,
            rule.IsActive,
        });
        logger.LogInformation("Created promotion rule {RuleId} ({RuleName})", id, rule.Name);
        return id;
    }

    public async Task UpdateAsync(PromotionRule rule, CancellationToken ct = default)
    {
        const string sql = """
            UPDATE promotion_rules SET
                name          = @Name,
                kind          = @Kind,
                include       = @Include,
                text_value    = @TextValue,
                numeric_value = @NumericValue,
                is_active     = @IsActive
            WHERE id = @Id
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, new
        {
            rule.Id,
            rule.Name,
            Kind = rule.Kind.ToString(),
            rule.Include,
            rule.TextValue,
            rule.NumericValue,
            rule.IsActive,
        });
        logger.LogInformation("Updated promotion rule {RuleId}", rule.Id);
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync("DELETE FROM promotion_rules WHERE id = @Id", new { Id = id });
        logger.LogInformation("Deleted promotion rule {RuleId}", id);
    }

    public async Task AssignToMerchantAsync(int ruleId, int merchantId, CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO promotion_rule_merchant_assignments (promotion_rule_id, merchant_id)
            VALUES (@RuleId, @MerchantId)
            ON CONFLICT DO NOTHING
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, new { RuleId = ruleId, MerchantId = merchantId });
    }

    public async Task UnassignFromMerchantAsync(int ruleId, int merchantId, CancellationToken ct = default)
    {
        const string sql = """
            DELETE FROM promotion_rule_merchant_assignments
            WHERE promotion_rule_id = @RuleId AND merchant_id = @MerchantId
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, new { RuleId = ruleId, MerchantId = merchantId });
    }

    public async Task AssignToMerchantFeedAsync(int ruleId, int merchantFeedId, CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO promotion_rule_merchant_feed_assignments (promotion_rule_id, merchant_feed_id)
            VALUES (@RuleId, @MerchantFeedId)
            ON CONFLICT DO NOTHING
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, new { RuleId = ruleId, MerchantFeedId = merchantFeedId });
    }

    public async Task UnassignFromMerchantFeedAsync(int ruleId, int merchantFeedId, CancellationToken ct = default)
    {
        const string sql = """
            DELETE FROM promotion_rule_merchant_feed_assignments
            WHERE promotion_rule_id = @RuleId AND merchant_feed_id = @MerchantFeedId
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, new { RuleId = ruleId, MerchantFeedId = merchantFeedId });
    }

    public async Task<HashSet<int>> GetByMerchantIdAssignmentsAsync(int ruleId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT merchant_id FROM promotion_rule_merchant_assignments
            WHERE promotion_rule_id = @RuleId
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var ids = await conn.QueryAsync<int>(sql, new { RuleId = ruleId });
        return ids.ToHashSet();
    }

    public async Task<HashSet<int>> GetByFeedIdAssignmentsAsync(int ruleId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT merchant_feed_id FROM promotion_rule_merchant_feed_assignments
            WHERE promotion_rule_id = @RuleId
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var ids = await conn.QueryAsync<int>(sql, new { RuleId = ruleId });
        return ids.ToHashSet();
    }

    private static PromotionRule ToModel(PromotionRuleRow row) => new()
    {
        Id = row.Id,
        Name = row.Name,
        Kind = Enum.Parse<RuleKind>(row.Kind),
        Include = row.Include,
        TextValue = row.TextValue,
        NumericValue = row.NumericValue,
        IsActive = row.IsActive,
        CreatedAt = row.CreatedAt.UtcDateTime,
        UpdatedAt = row.UpdatedAt.UtcDateTime,
    };

    private sealed class PromotionRuleRow
    {
        public int Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public string Kind { get; init; } = string.Empty;
        public bool Include { get; init; }
        public string? TextValue { get; init; }
        public int? NumericValue { get; init; }
        public bool IsActive { get; init; }
        public DateTimeOffset CreatedAt { get; init; }
        public DateTimeOffset UpdatedAt { get; init; }
    }
}
