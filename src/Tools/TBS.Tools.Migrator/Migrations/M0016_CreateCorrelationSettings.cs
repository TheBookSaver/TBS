using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

/// <summary>
/// Splits the correlation-stage thresholds out of the old tiered filter_settings tables (see
/// M0014_CreateFilterSettingsTables) into their own dedicated tiered tables, since those
/// thresholds (used by TBS.Services.Correlation, after promotion) are unrelated to the pre-promotion
/// selection criteria now handled by the dynamic promotion_rules system (see
/// M0015_CreatePromotionRules). The old filter_settings/merchant_filter_settings/
/// merchant_feed_filter_settings tables are dropped by this migration - MaxSellRank/
/// AllowedCategories/AllowedProductTypes/MinSubMerchantCount are superseded by promotion_rules
/// (MinSubMerchantCount is intentionally not carried forward - sub-merchant rules are deferred).
/// </summary>
[Migration(0016, "Split correlation thresholds into correlation_settings tables; drop old filter_settings tables")]
public class M0016_CreateCorrelationSettings : Migration
{
    public override void Up()
    {
        Create.Table("correlation_settings")
            .WithColumn("id")                                    .AsInt32().PrimaryKey().Identity()
            .WithColumn("correlation_auto_threshold")            .AsDouble().NotNullable().WithDefaultValue(0.90)
            .WithColumn("new_core_product_threshold")            .AsDouble().NotNullable().WithDefaultValue(0.40)
            .WithColumn("candidate_auto_promote_merchant_count") .AsInt32().NotNullable().WithDefaultValue(3)
            .WithColumn("created_at")                            .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset)
            .WithColumn("updated_at")                            .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Insert.IntoTable("correlation_settings").Row(new
        {
            correlation_auto_threshold = 0.90,
            new_core_product_threshold = 0.40,
            candidate_auto_promote_merchant_count = 3,
        });

        Execute.Sql("""
            CREATE TRIGGER trg_correlation_settings_updated_at
            BEFORE UPDATE ON correlation_settings
            FOR EACH ROW EXECUTE FUNCTION set_updated_at();
            """);

        Create.Table("merchant_correlation_settings")
            .WithColumn("id")                                    .AsInt32().PrimaryKey().Identity()
            .WithColumn("merchant_id")                           .AsInt32().NotNullable().ForeignKey("merchants", "id").OnDelete(System.Data.Rule.Cascade)
            .WithColumn("correlation_auto_threshold")            .AsDouble().Nullable()
            .WithColumn("new_core_product_threshold")            .AsDouble().Nullable()
            .WithColumn("candidate_auto_promote_merchant_count") .AsInt32().Nullable()
            .WithColumn("created_at")                            .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset)
            .WithColumn("updated_at")                            .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Create.UniqueConstraint("uq_merchant_correlation_settings_merchant_id")
            .OnTable("merchant_correlation_settings").Column("merchant_id");

        Execute.Sql("""
            CREATE TRIGGER trg_merchant_correlation_settings_updated_at
            BEFORE UPDATE ON merchant_correlation_settings
            FOR EACH ROW EXECUTE FUNCTION set_updated_at();
            """);

        Create.Table("merchant_feed_correlation_settings")
            .WithColumn("id")                                    .AsInt32().PrimaryKey().Identity()
            .WithColumn("merchant_feed_id")                      .AsInt32().NotNullable().ForeignKey("merchant_feeds", "id").OnDelete(System.Data.Rule.Cascade)
            .WithColumn("correlation_auto_threshold")            .AsDouble().Nullable()
            .WithColumn("new_core_product_threshold")            .AsDouble().Nullable()
            .WithColumn("candidate_auto_promote_merchant_count") .AsInt32().Nullable()
            .WithColumn("created_at")                            .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset)
            .WithColumn("updated_at")                            .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Create.UniqueConstraint("uq_merchant_feed_correlation_settings_merchant_feed_id")
            .OnTable("merchant_feed_correlation_settings").Column("merchant_feed_id");

        Execute.Sql("""
            CREATE TRIGGER trg_merchant_feed_correlation_settings_updated_at
            BEFORE UPDATE ON merchant_feed_correlation_settings
            FOR EACH ROW EXECUTE FUNCTION set_updated_at();
            """);

        Delete.Table("merchant_feed_filter_settings");
        Delete.Table("merchant_filter_settings");
        Delete.Table("filter_settings");
    }

    public override void Down()
    {
        Delete.Table("merchant_feed_correlation_settings");
        Delete.Table("merchant_correlation_settings");
        Delete.Table("correlation_settings");
    }
}
