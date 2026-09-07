using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

/// <summary>
/// Creates the PostgreSQL merchant_products table: the "promoted" layer between raw ClickHouse
/// ingestion (TBS.Services.MerchantFeed -> ClickHouse merchant_products, high-volume/disposable) and the
/// curated core_products catalog. TBS.Services.LakeProcessor writes here after filtering; TBS.Services.Correlation reads
/// from here to match rows against core_products.
///
/// Upsert semantics (see TBS.DataAccess.PostgreSQL.MerchantProductListingRepository):
///   - Volatile fields (title, availability, price, currency, sale_price) are always overwritten.
///   - Enrichment fields (description, image_link, brand, gtin, mpn, product_type,
///     google_product_category, item_group_id, is_adult, condition) are merged via COALESCE(new, existing)
///     so previously-learned data is never erased by a feed pull that temporarily omits it.
///   - product_detail_json is merged via the native jsonb "||" operator (new keys win, old keys
///     not present in the new pull are preserved) - see M0007/XmlFeedParser for the flat-object shape.
///   - correlation_status / core_product_id / correlated_at are NEVER touched by promotion - only
///     TBS.Services.Correlation writes these.
///   - is_active defaults to true and is a manual-only publishing gate, independent of all of the above.
/// </summary>
[Migration(0008, "Create PostgreSQL merchant_products (promoted layer)")]
public class M0008_CreateMerchantProductListings : Migration
{
    public override void Up()
    {
        Create.Table("merchant_products")
            .WithColumn("id")                       .AsInt64().PrimaryKey().Identity()
            .WithColumn("merchant_id")               .AsInt32().NotNullable().ForeignKey("merchants", "id").OnDelete(System.Data.Rule.Cascade)
            .WithColumn("external_id")                .AsString().NotNullable()

            // Volatile fields - always overwritten on promotion
            .WithColumn("title")                      .AsString().NotNullable()
            .WithColumn("availability")                .AsString().Nullable()
            .WithColumn("price")                        .AsDecimal(12, 2).NotNullable().WithDefaultValue(0)
            .WithColumn("currency")                      .AsFixedLengthString(3).NotNullable().WithDefaultValue("TRY")
            .WithColumn("sale_price")                     .AsDecimal(12, 2).Nullable()

            // Enrichment fields - merged via COALESCE(new, existing) on promotion
            .WithColumn("description")                     .AsString().Nullable()
            .WithColumn("link")                             .AsString().Nullable()
            .WithColumn("image_link")                        .AsString().Nullable()
            .WithColumn("gtin")                               .AsString().Nullable()
            .WithColumn("mpn")                                .AsString().Nullable()
            .WithColumn("brand")                               .AsString().Nullable()
            .WithColumn("condition")                            .AsString().Nullable()
            .WithColumn("is_adult")                              .AsBoolean().Nullable()
            .WithColumn("google_product_category")               .AsString().Nullable()
            .WithColumn("product_type")                           .AsString().Nullable()
            .WithColumn("item_group_id")                           .AsString().Nullable()

            // Merged via native jsonb "||" (see class remarks)
            .WithColumn("product_detail_json")                     .AsCustom("JSONB").NotNullable().WithDefaultValue("{}")

            // Recomputed by the promotion/filter pipeline every cycle
            .WithColumn("sell_rank")                                 .AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("sub_merchant_count")                         .AsInt32().NotNullable().WithDefaultValue(0)

            // Manual-only publishing gate - never touched by automated promotion
            .WithColumn("is_active")                                   .AsBoolean().NotNullable().WithDefaultValue(true)

            // Correlation state - written only by TBS.Services.Correlation, never by promotion.
            // Stored as smallint (0=Pending, 1=AutoCorrelated, 2=ApprovedByOperator,
            // 3=RejectedByOperator - see TBS.DataModel.Models.Product.CorrelationStatus) rather than
            // text, for storage/index performance at the expected multi-hundred-million-row scale.
            .WithColumn("correlation_status")                           .AsInt16().NotNullable().WithDefaultValue(0)
            .WithColumn("core_product_id")                               .AsInt32().Nullable().ForeignKey("core_products", "id")
            .WithColumn("correlated_at")                                  .AsDateTimeOffset().Nullable()

            .WithColumn("first_promoted_at")                               .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset)
            .WithColumn("last_seen_at")                                     .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset)
            .WithColumn("created_at")                                        .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset)
            .WithColumn("updated_at")                                         .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Create.UniqueConstraint("uq_merchant_products_merchant_external")
            .OnTable("merchant_products").Columns("merchant_id", "external_id");

        Create.Index("ix_merchant_products_core_product_id").OnTable("merchant_products").OnColumn("core_product_id");
        Create.Index("ix_merchant_products_correlation_status").OnTable("merchant_products").OnColumn("correlation_status");
        Create.Index("ix_merchant_products_is_active").OnTable("merchant_products").OnColumn("is_active");

        Execute.Sql("""
            CREATE TRIGGER trg_merchant_products_updated_at
            BEFORE UPDATE ON merchant_products
            FOR EACH ROW EXECUTE FUNCTION set_updated_at();
            """);
    }

    public override void Down()
    {
        Delete.Table("merchant_products");
    }
}
