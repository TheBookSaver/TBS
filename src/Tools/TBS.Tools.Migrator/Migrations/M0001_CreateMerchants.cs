using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

[Migration(0001, "Create merchant tables")]
public class M0001_CreateMerchants : Migration
{
    public override void Up()
    {
        Execute.Sql("""
            CREATE OR REPLACE FUNCTION set_updated_at()
            RETURNS TRIGGER AS $$
            BEGIN
                NEW.updated_at = NOW();
                RETURN NEW;
            END;
            $$ LANGUAGE plpgsql;
            """);

        Create.Table("site_versions")
            .WithColumn("code")       .AsFixedLengthString(2).PrimaryKey().NotNullable()
            .WithColumn("name")       .AsString().NotNullable()
            .WithColumn("created_at") .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Insert.IntoTable("site_versions").Row(new { code = "TR", name = "Turkey" });
        Insert.IntoTable("site_versions").Row(new { code = "GB", name = "United Kingdom" });
        Insert.IntoTable("site_versions").Row(new { code = "IE", name = "Ireland" });
        Insert.IntoTable("site_versions").Row(new { code = "EU", name = "European Union" });

        Create.Table("merchants")
            .WithColumn("id")               .AsInt32().PrimaryKey().Identity()
            .WithColumn("name")             .AsString().NotNullable()
            .WithColumn("slogan")           .AsString().Nullable()
            .WithColumn("website_url")      .AsString().Nullable()
            .WithColumn("logo_url")         .AsString().Nullable()
            .WithColumn("country")          .AsFixedLengthString(2).Nullable()
            .WithColumn("provider_type")    .AsString().NotNullable()
            .WithColumn("feed_url")         .AsString().Nullable()
            .WithColumn("feed_active")      .AsBoolean().NotNullable().WithDefaultValue(true)
            .WithColumn("scraping_active")  .AsBoolean().NotNullable().WithDefaultValue(true)
            .WithColumn("publishing_active").AsBoolean().NotNullable().WithDefaultValue(true)
            .WithColumn("notes")            .AsString().Nullable()
            .WithColumn("tags")             .AsCustom("TEXT[]").NotNullable().WithDefaultValue("{}")
            .WithColumn("created_at")       .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset)
            .WithColumn("updated_at")       .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Create.Index("ix_merchants_provider_type").OnTable("merchants").OnColumn("provider_type");

        Execute.Sql("""
            CREATE TRIGGER trg_merchants_updated_at
            BEFORE UPDATE ON merchants
            FOR EACH ROW EXECUTE FUNCTION set_updated_at();
            """);

        Create.Table("sub_merchants")
            .WithColumn("id")               .AsInt32().PrimaryKey().Identity()
            .WithColumn("merchant_id")      .AsInt32().NotNullable().ForeignKey("merchants", "id")
            .WithColumn("name")             .AsString().NotNullable()
            .WithColumn("external_id")      .AsString().Nullable()
            .WithColumn("publishing_active").AsBoolean().NotNullable().WithDefaultValue(true)
            .WithColumn("notes")            .AsString().Nullable()
            .WithColumn("tags")             .AsCustom("TEXT[]").NotNullable().WithDefaultValue("{}")
            .WithColumn("created_at")       .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset)
            .WithColumn("updated_at")       .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Create.Index("ix_sub_merchants_merchant_id").OnTable("sub_merchants").OnColumn("merchant_id");

        Execute.Sql("""
            CREATE TRIGGER trg_sub_merchants_updated_at
            BEFORE UPDATE ON sub_merchants
            FOR EACH ROW EXECUTE FUNCTION set_updated_at();
            """);

        Create.Table("merchant_contacts")
            .WithColumn("id")         .AsInt32().PrimaryKey().Identity()
            .WithColumn("merchant_id").AsInt32().NotNullable().ForeignKey("merchants", "id")
            .WithColumn("type")       .AsString().NotNullable()
            .WithColumn("value")      .AsString().NotNullable()
            .WithColumn("is_primary") .AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("created_at") .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Create.Index("ix_merchant_contacts_merchant_id").OnTable("merchant_contacts").OnColumn("merchant_id");

        Create.Table("merchant_site_versions")
            .WithColumn("merchant_id").AsInt32().NotNullable().ForeignKey("merchants", "id")
            .WithColumn("site_code")  .AsFixedLengthString(2).NotNullable().ForeignKey("site_versions", "code")
            .WithColumn("is_listed")  .AsBoolean().NotNullable().WithDefaultValue(false);

        Create.PrimaryKey("pk_merchant_site_versions")
            .OnTable("merchant_site_versions")
            .Columns("merchant_id", "site_code");
    }

    public override void Down()
    {
        Delete.Table("merchant_site_versions");
        Delete.Table("merchant_contacts");
        Delete.Table("sub_merchants");
        Delete.Table("merchants");
        Delete.Table("site_versions");
        Execute.Sql("DROP FUNCTION IF EXISTS set_updated_at;");
    }
}
