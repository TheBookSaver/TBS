using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

[Migration(0013, "Add per-feed max_pages to merchant_feeds")]
public class M0013_AddMaxPagesToMerchantFeeds : Migration
{
    public override void Up()
    {
        Alter.Table("merchant_feeds")
            .AddColumn("max_pages").AsInt32().NotNullable().WithDefaultValue(500);
    }

    public override void Down()
    {
        Delete.Column("max_pages").FromTable("merchant_feeds");
    }
}
