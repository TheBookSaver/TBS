using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

[Migration(0010, "Add paging_param_name and paging_start_value to merchant_feeds")]
public class M0010_AddPagingToMerchantFeeds : Migration
{
    public override void Up()
    {
        Alter.Table("merchant_feeds")
            .AddColumn("paging_param_name").AsString().Nullable()
            .AddColumn("paging_start_value").AsInt32().Nullable();
    }

    public override void Down()
    {
        Delete.Column("paging_param_name").FromTable("merchant_feeds");
        Delete.Column("paging_start_value").FromTable("merchant_feeds");
    }
}
