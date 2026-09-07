using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

[Migration(0012, "Add per-feed page_delay_ms, error_cooldown_ms, and max_retries to merchant_feeds")]
public class M0012_AddFeedDelaysToMerchantFeeds : Migration
{
    public override void Up()
    {
        Alter.Table("merchant_feeds")
            .AddColumn("page_delay_ms").AsInt32().NotNullable().WithDefaultValue(300)
            .AddColumn("error_cooldown_ms").AsInt32().NotNullable().WithDefaultValue(2000)
            .AddColumn("max_retries").AsInt32().NotNullable().WithDefaultValue(3);
    }

    public override void Down()
    {
        Delete.Column("page_delay_ms").FromTable("merchant_feeds");
        Delete.Column("error_cooldown_ms").FromTable("merchant_feeds");
        Delete.Column("max_retries").FromTable("merchant_feeds");
    }
}
