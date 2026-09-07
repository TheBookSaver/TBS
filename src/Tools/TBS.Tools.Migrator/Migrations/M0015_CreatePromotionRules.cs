using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

/// <summary>
/// Creates the dynamic product-selection rule system used by TBS.Services.LakeProcessor's promotion
/// pipeline in place of the previous fixed-field filter_settings tables (see
/// M0014_CreateFilterSettingsTables):
///   - promotion_rules: one row per atomic rule (kind + include/exclude + parameter value).
///   - promotion_rule_merchant_assignments: many-to-many, assigns a rule to a specific merchant.
///   - promotion_rule_merchant_feed_assignments: many-to-many, assigns a rule to a specific feed.
///
/// A rule with no rows in either assignment table is a "general" rule that applies to every
/// merchant/feed. When evaluating a product for promotion, all applicable rules (general +
/// assigned to its merchant + assigned to its feed) must pass (logical AND).
/// </summary>
[Migration(0015, "Create dynamic promotion_rules tables (rules + merchant/feed assignments)")]
public class M0015_CreatePromotionRules : Migration
{
    public override void Up()
    {
        Create.Table("promotion_rules")
            .WithColumn("id")             .AsInt32().PrimaryKey().Identity()
            .WithColumn("name")           .AsString(200).NotNullable()
            .WithColumn("kind")           .AsString(50).NotNullable()
            .WithColumn("include")        .AsBoolean().NotNullable().WithDefaultValue(true)
            .WithColumn("text_value")     .AsString(500).Nullable()
            .WithColumn("numeric_value")  .AsInt32().Nullable()
            .WithColumn("is_active")      .AsBoolean().NotNullable().WithDefaultValue(true)
            .WithColumn("created_at")     .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset)
            .WithColumn("updated_at")     .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Execute.Sql("""
            CREATE TRIGGER trg_promotion_rules_updated_at
            BEFORE UPDATE ON promotion_rules
            FOR EACH ROW EXECUTE FUNCTION set_updated_at();
            """);

        Create.Table("promotion_rule_merchant_assignments")
            .WithColumn("id")             .AsInt32().PrimaryKey().Identity()
            .WithColumn("promotion_rule_id").AsInt32().NotNullable().ForeignKey("promotion_rules", "id").OnDelete(System.Data.Rule.Cascade)
            .WithColumn("merchant_id")    .AsInt32().NotNullable().ForeignKey("merchants", "id").OnDelete(System.Data.Rule.Cascade)
            .WithColumn("created_at")     .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Create.UniqueConstraint("uq_promotion_rule_merchant_assignments")
            .OnTable("promotion_rule_merchant_assignments").Columns("promotion_rule_id", "merchant_id");

        Create.Index("ix_promotion_rule_merchant_assignments_merchant_id")
            .OnTable("promotion_rule_merchant_assignments").OnColumn("merchant_id");

        Create.Table("promotion_rule_merchant_feed_assignments")
            .WithColumn("id")             .AsInt32().PrimaryKey().Identity()
            .WithColumn("promotion_rule_id").AsInt32().NotNullable().ForeignKey("promotion_rules", "id").OnDelete(System.Data.Rule.Cascade)
            .WithColumn("merchant_feed_id").AsInt32().NotNullable().ForeignKey("merchant_feeds", "id").OnDelete(System.Data.Rule.Cascade)
            .WithColumn("created_at")     .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Create.UniqueConstraint("uq_promotion_rule_merchant_feed_assignments")
            .OnTable("promotion_rule_merchant_feed_assignments").Columns("promotion_rule_id", "merchant_feed_id");

        Create.Index("ix_promotion_rule_merchant_feed_assignments_merchant_feed_id")
            .OnTable("promotion_rule_merchant_feed_assignments").OnColumn("merchant_feed_id");

        // Seed a general MaxSellRank rule preserving the previous global default (100,000),
        // so existing promotion behavior doesn't silently change for unassigned merchants/feeds.
        Insert.IntoTable("promotion_rules").Row(new
        {
            name = "Default max sell rank",
            kind = "MaxSellRank",
            include = true,
            numeric_value = 100_000,
        });
    }

    public override void Down()
    {
        Delete.Table("promotion_rule_merchant_feed_assignments");
        Delete.Table("promotion_rule_merchant_assignments");
        Delete.Table("promotion_rules");
    }
}
