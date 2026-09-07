using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

[Migration(0004, "Create feed_schemas table and link merchant_feeds to a reusable schema")]
public class M0004_CreateFeedSchemas : Migration
{
    public override void Up()
    {
        Create.Table("feed_schemas")
            .WithColumn("id")           .AsInt32().PrimaryKey().Identity()
            .WithColumn("name")         .AsString().NotNullable().Unique()
            .WithColumn("format")       .AsString().NotNullable()          // xml | csv | json
            .WithColumn("description")  .AsString().Nullable()
            .WithColumn("field_mappings").AsCustom("JSONB").NotNullable().WithDefaultValue("{}")
            .WithColumn("is_built_in")  .AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("created_at")   .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset)
            .WithColumn("updated_at")   .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Create.Index("ix_feed_schemas_format").OnTable("feed_schemas").OnColumn("format");

        Execute.Sql("""
            CREATE TRIGGER trg_feed_schemas_updated_at
            BEFORE UPDATE ON feed_schemas
            FOR EACH ROW EXECUTE FUNCTION set_updated_at();
            """);

        Alter.Table("merchant_feeds")
            .AddColumn("schema_id").AsInt32().Nullable()
                .ForeignKey("feed_schemas", "id");

        Create.Index("ix_merchant_feeds_schema_id").OnTable("merchant_feeds").OnColumn("schema_id");

        Insert.IntoTable("feed_schemas").Row(new
        {
            name = "Google Shopping XML (RSS 2.0 + g: namespace)",
            format = "xml",
            description = "Standard Google Merchant Center product feed using RSS 2.0 with the g: namespace.",
            field_mappings = """
                {
                  "item_path": "//channel/item",
                  "fields": {
                    "external_id": "g:id",
                    "title": "g:title",
                    "link": "g:link",
                    "price": "g:price",
                    "availability": "g:availability",
                    "condition": "g:condition",
                    "gtin": "g:gtin"
                  }
                }
                """,
            is_built_in = true
        });

        Insert.IntoTable("feed_schemas").Row(new
        {
            name = "Generic CSV Product Feed",
            format = "csv",
            description = "Comma-separated feed with a header row matching common Google product attributes.",
            field_mappings = """
                {
                  "delimiter": ",",
                  "has_header": true,
                  "fields": {
                    "external_id": "id",
                    "title": "title",
                    "link": "link",
                    "price": "price",
                    "availability": "availability",
                    "condition": "condition",
                    "gtin": "gtin"
                  }
                }
                """,
            is_built_in = true
        });

        Insert.IntoTable("feed_schemas").Row(new
        {
            name = "Google Content API JSON",
            format = "json",
            description = "Product attributes as returned by the Google Content API for Shopping.",
            field_mappings = """
                {
                  "item_path": "$.items[*]",
                  "fields": {
                    "external_id": "$.id",
                    "title": "$.title",
                    "link": "$.link",
                    "price": "$.price.value",
                    "availability": "$.availability",
                    "condition": "$.condition",
                    "gtin": "$.gtin"
                  }
                }
                """,
            is_built_in = true
        });
    }

    public override void Down()
    {
        Delete.Index("ix_merchant_feeds_schema_id").OnTable("merchant_feeds");
        Delete.ForeignKey().FromTable("merchant_feeds").ForeignColumn("schema_id").ToTable("feed_schemas").PrimaryColumn("id");
        Delete.Column("schema_id").FromTable("merchant_feeds");
        Delete.Table("feed_schemas");
    }
}
