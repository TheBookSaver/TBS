using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

/// <summary>
/// Adds seller_name and seller_price (stamp-once semantics) to merchant_products and drops
/// sub_merchant_count. Sub-merchant data now lives in ClickHouse B (merchant_product_sellers /
/// product_core_mapping). seller_name/seller_price are populated once at first promotion and never
/// updated again — see MerchantProductListingRepository.PromoteBatchAsync for the
/// COALESCE(existing, EXCLUDED) upsert that enforces this.
/// </summary>
[Migration(0017, "Add seller_name/seller_price to merchant_products; drop sub_merchant_count")]
public class M0017_AddSellerToMerchantProducts : Migration
{
    public override void Up()
    {
        Alter.Table("merchant_products")
            .AddColumn("seller_name")  .AsString().Nullable()
            .AddColumn("seller_price") .AsDecimal(12, 2).Nullable();

        Delete.Column("sub_merchant_count").FromTable("merchant_products");
    }

    public override void Down()
    {
        Delete.Column("seller_name").FromTable("merchant_products");
        Delete.Column("seller_price").FromTable("merchant_products");

        Alter.Table("merchant_products")
            .AddColumn("sub_merchant_count").AsInt32().NotNullable().WithDefaultValue(0);
    }
}
