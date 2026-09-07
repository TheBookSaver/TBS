using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

/// <summary>
/// Creates the tiered promotion-filter settings tables that back TBS.Services.LakeProcessor's FilterPipeline:
///   - filter_settings: exactly one global baseline row (all columns non-nullable).
///   - merchant_filter_settings: zero-or-one override row per merchant (all override columns nullable;
///     null means "inherit from filter_settings").
///   - merchant_feed_filter_settings: zero-or-one override row per merchant_feed (all override
///     columns nullable; null means "inherit from filter_settings").
///
/// Resolution precedence (see TBS.DataAccess.PostgreSQL.FilterSettingsResolver):
///   merchant_filter_settings > merchant_feed_filter_settings > filter_settings,
/// merged field-by-field via COALESCE. List columns (allowed_categories/allowed_product_types)
/// fully replace the parent tier's list when non-null - they are never unioned across tiers.
/// </summary>
[Migration(0014, "Create tiered filter_settings tables (global/merchant/merchant_feed)")]
public class M0014_CreateFilterSettingsTables : Migration
{
    public override void Up()
    {
        Create.Table("filter_settings")
            .WithColumn("id")                                  .AsInt32().PrimaryKey().Identity()
            .WithColumn("max_sell_rank")                       .AsInt32().NotNullable().WithDefaultValue(100_000)
            .WithColumn("min_sub_merchant_count")               .AsInt32().NotNullable().WithDefaultValue(3)
            .WithColumn("correlation_auto_threshold")            .AsDouble().NotNullable().WithDefaultValue(0.90)
            .WithColumn("new_core_product_threshold")            .AsDouble().NotNullable().WithDefaultValue(0.40)
            .WithColumn("candidate_auto_promote_merchant_count")  .AsInt32().NotNullable().WithDefaultValue(3)
            .WithColumn("allowed_categories")                     .AsCustom("TEXT[]").Nullable()
            .WithColumn("allowed_product_types")                  .AsCustom("TEXT[]").Nullable()
            .WithColumn("created_at")                             .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset)
            .WithColumn("updated_at")                             .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        // FluentMigrator's WithDefaultValue(...) can't express a valid Postgres array literal, so
        // the array columns are created nullable above and fixed up with raw SQL here (default
        // '{}' + NOT NULL), before any rows exist.
        Execute.Sql("ALTER TABLE filter_settings ALTER COLUMN allowed_categories SET DEFAULT '{}';");
        Execute.Sql("ALTER TABLE filter_settings ALTER COLUMN allowed_categories SET NOT NULL;");
        Execute.Sql("ALTER TABLE filter_settings ALTER COLUMN allowed_product_types SET DEFAULT '{}';");
        Execute.Sql("ALTER TABLE filter_settings ALTER COLUMN allowed_product_types SET NOT NULL;");

        // Exactly one global row. Seed it now with the current appsettings.json-era defaults.
        Insert.IntoTable("filter_settings").Row(new
        {
            max_sell_rank = 100_000,
            min_sub_merchant_count = 3,
            correlation_auto_threshold = 0.90,
            new_core_product_threshold = 0.40,
            candidate_auto_promote_merchant_count = 3,
        });

        Execute.Sql("""
            CREATE TRIGGER trg_filter_settings_updated_at
            BEFORE UPDATE ON filter_settings
            FOR EACH ROW EXECUTE FUNCTION set_updated_at();
            """);

        Create.Table("merchant_filter_settings")
            .WithColumn("id")                                  .AsInt32().PrimaryKey().Identity()
            .WithColumn("merchant_id")                         .AsInt32().NotNullable().ForeignKey("merchants", "id").OnDelete(System.Data.Rule.Cascade)
            .WithColumn("max_sell_rank")                       .AsInt32().Nullable()
            .WithColumn("min_sub_merchant_count")               .AsInt32().Nullable()
            .WithColumn("correlation_auto_threshold")            .AsDouble().Nullable()
            .WithColumn("new_core_product_threshold")            .AsDouble().Nullable()
            .WithColumn("candidate_auto_promote_merchant_count")  .AsInt32().Nullable()
            .WithColumn("allowed_categories")                     .AsCustom("TEXT[]").Nullable()
            .WithColumn("allowed_product_types")                  .AsCustom("TEXT[]").Nullable()
            .WithColumn("created_at")                             .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset)
            .WithColumn("updated_at")                             .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Create.UniqueConstraint("uq_merchant_filter_settings_merchant_id")
            .OnTable("merchant_filter_settings").Column("merchant_id");

        Execute.Sql("""
            CREATE TRIGGER trg_merchant_filter_settings_updated_at
            BEFORE UPDATE ON merchant_filter_settings
            FOR EACH ROW EXECUTE FUNCTION set_updated_at();
            """);

        Create.Table("merchant_feed_filter_settings")
            .WithColumn("id")                                  .AsInt32().PrimaryKey().Identity()
            .WithColumn("merchant_feed_id")                    .AsInt32().NotNullable().ForeignKey("merchant_feeds", "id").OnDelete(System.Data.Rule.Cascade)
            .WithColumn("max_sell_rank")                       .AsInt32().Nullable()
            .WithColumn("min_sub_merchant_count")               .AsInt32().Nullable()
            .WithColumn("correlation_auto_threshold")            .AsDouble().Nullable()
            .WithColumn("new_core_product_threshold")            .AsDouble().Nullable()
            .WithColumn("candidate_auto_promote_merchant_count")  .AsInt32().Nullable()
            .WithColumn("allowed_categories")                     .AsCustom("TEXT[]").Nullable()
            .WithColumn("allowed_product_types")                  .AsCustom("TEXT[]").Nullable()
            .WithColumn("created_at")                             .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset)
            .WithColumn("updated_at")                             .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Create.UniqueConstraint("uq_merchant_feed_filter_settings_merchant_feed_id")
            .OnTable("merchant_feed_filter_settings").Column("merchant_feed_id");

        Execute.Sql("""
            CREATE TRIGGER trg_merchant_feed_filter_settings_updated_at
            BEFORE UPDATE ON merchant_feed_filter_settings
            FOR EACH ROW EXECUTE FUNCTION set_updated_at();
            """);
    }

    public override void Down()
    {
        Delete.Table("merchant_feed_filter_settings");
        Delete.Table("merchant_filter_settings");
        Delete.Table("filter_settings");
    }
}
