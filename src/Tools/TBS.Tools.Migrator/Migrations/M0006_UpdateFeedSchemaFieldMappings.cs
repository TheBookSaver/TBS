using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

/// <summary>
/// Corrects and expands the field_mappings JSON on the built-in feed_schemas seeded by M0004
/// to match the finalized TBS.DataModel.Models.Product.MerchantProduct column set (Description,
/// ImageLink, SalePrice, Mpn, Brand, IsAdult, GoogleProductCategory, ProductType, ItemGroupId
/// were missing/mismatched previously). Implemented as an UPDATE (not an edit to M0004) so it
/// applies cleanly whether M0004 already ran on this database or not.
/// </summary>
[Migration(0006, "Correct and expand built-in feed_schemas field_mappings to match finalized MerchantProduct columns")]
public class M0006_UpdateFeedSchemaFieldMappings : Migration
{
    public override void Up()
    {
        Execute.Sql("""
            UPDATE feed_schemas SET field_mappings = '{
                "item_path": "//channel/item",
                "fields": {
                    "external_id": "g:id",
                    "title": "title",
                    "description": "description",
                    "link": "link",
                    "image_link": "g:image_link",
                    "availability": "g:availability",
                    "price": "g:price",
                    "sale_price": "g:sale_price",
                    "gtin": "g:gtin",
                    "mpn": "g:mpn",
                    "brand": "g:brand",
                    "condition": "g:condition",
                    "adult": "g:adult",
                    "google_product_category": "g:google_product_category",
                    "product_type": "g:product_type",
                    "item_group_id": "g:item_group_id"
                }
            }'::jsonb
            WHERE name = 'Google Shopping XML (RSS 2.0 + g: namespace)' AND is_built_in = true;
            """);

        Execute.Sql("""
            UPDATE feed_schemas SET field_mappings = '{
                "delimiter": ",",
                "has_header": true,
                "fields": {
                    "external_id": "id",
                    "title": "title",
                    "description": "description",
                    "link": "link",
                    "image_link": "image_link",
                    "availability": "availability",
                    "price": "price",
                    "sale_price": "sale_price",
                    "gtin": "gtin",
                    "mpn": "mpn",
                    "brand": "brand",
                    "condition": "condition",
                    "adult": "adult",
                    "google_product_category": "google_product_category",
                    "product_type": "product_type",
                    "item_group_id": "item_group_id"
                }
            }'::jsonb
            WHERE name = 'Generic CSV Product Feed' AND is_built_in = true;
            """);

        Execute.Sql("""
            UPDATE feed_schemas SET field_mappings = '{
                "item_path": "$.items[*]",
                "fields": {
                    "external_id": "$.id",
                    "title": "$.title",
                    "description": "$.description",
                    "link": "$.link",
                    "image_link": "$.imageLink",
                    "availability": "$.availability",
                    "price": "$.price.value",
                    "sale_price": "$.salePrice.value",
                    "gtin": "$.gtin",
                    "mpn": "$.mpn",
                    "brand": "$.brand",
                    "condition": "$.condition",
                    "adult": "$.adult",
                    "google_product_category": "$.googleProductCategory",
                    "product_type": "$.productTypes[0]",
                    "item_group_id": "$.itemGroupId"
                }
            }'::jsonb
            WHERE name = 'Google Content API JSON' AND is_built_in = true;
            """);
    }

    public override void Down()
    {
        // Intentionally left as a forward-only data correction; the prior (incomplete) mapping
        // is not worth restoring. Down() is a no-op.
    }
}
