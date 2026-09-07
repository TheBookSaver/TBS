using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

/// <summary>
/// Fixes the Google Shopping XML feed schema field mappings. M0006 incorrectly left title,
/// description, and link without the g: namespace prefix. In Google Shopping RSS 2.0, ALL
/// product-level fields use the g: namespace (xmlns:g="http://base.google.com/ns/1.0").
/// The plain &lt;title&gt; and &lt;link&gt; tags belong to the RSS channel element, not the item.
/// This caused title and description to parse as empty strings for all Idefix products.
/// </summary>
[Migration(0021, "Fix Google Shopping XML schema: add g: prefix to title, description, link")]
public class M0021_FixGoogleShoppingSchema : Migration
{
    public override void Up()
    {
        Execute.Sql("""
            UPDATE feed_schemas
            SET field_mappings = '{
                "item_path": "//channel/item",
                "fields": {
                    "external_id":             "g:id",
                    "title":                   "g:title",
                    "description":             "g:description",
                    "link":                    "g:link",
                    "image_link":              "g:image_link",
                    "availability":            "g:availability",
                    "price":                   "g:price",
                    "sale_price":              "g:sale_price",
                    "gtin":                    "g:gtin",
                    "mpn":                     "g:mpn",
                    "brand":                   "g:brand",
                    "condition":               "g:condition",
                    "adult":                   "g:adult",
                    "google_product_category": "g:google_product_category",
                    "product_type":            "g:product_type",
                    "item_group_id":           "g:item_group_id"
                }
            }'::jsonb
            WHERE name = 'Google Shopping XML (RSS 2.0 + g: namespace)' AND is_built_in = true;
            """);
    }

    public override void Down()
    {
        // Revert to the (broken) M0006 mapping
        Execute.Sql("""
            UPDATE feed_schemas
            SET field_mappings = '{
                "item_path": "//channel/item",
                "fields": {
                    "external_id":             "g:id",
                    "title":                   "title",
                    "description":             "description",
                    "link":                    "link",
                    "image_link":              "g:image_link",
                    "availability":            "g:availability",
                    "price":                   "g:price",
                    "sale_price":              "g:sale_price",
                    "gtin":                    "g:gtin",
                    "mpn":                     "g:mpn",
                    "brand":                   "g:brand",
                    "condition":               "g:condition",
                    "adult":                   "g:adult",
                    "google_product_category": "g:google_product_category",
                    "product_type":            "g:product_type",
                    "item_group_id":           "g:item_group_id"
                }
            }'::jsonb
            WHERE name = 'Google Shopping XML (RSS 2.0 + g: namespace)' AND is_built_in = true;
            """);
    }
}
