using System.Data;
using FluentMigrator;

namespace TBS.Web.Migrations.Migrations;

/// <summary>
/// Saved books ("wishlist"), which doubles as the price-alert subscription list.
/// This ships first; the multi-merchant basket optimiser is a later phase and
/// will get its own tables rather than overloading these.
///
/// product_id references core_products.id in the operational database. No
/// foreign key is possible across instances, so a wishlist row can outlive its
/// product.
///
/// That is why the title/author/image snapshot columns exist. Without them an
/// orphaned item could not be rendered at all — the catalogue data lives in
/// another database and is gone — so a saved list would silently lose entries,
/// which is indistinguishable from data loss to the user. With the snapshot the
/// item can be shown greyed out as unavailable, with a remove button, and it
/// also survives a transient sync gap without the row appearing to vanish.
/// </summary>
[Migration(0003, "Create web.wishlist_items")]
public class M0003_CreateWishlistItems : Migration
{
    public override void Up()
    {
        Create.Table("wishlist_items").InSchema("web")
            .WithColumn("id")              .AsInt64().PrimaryKey().Identity()
            .WithColumn("user_id")         .AsGuid().NotNullable()
            .WithColumn("product_id")      .AsInt32().NotNullable()
            // When set, the user is alerted once the cheapest offer falls to or
            // below this value. Currency is stored alongside because the target
            // is only meaningful in the currency the user chose it in.
            .WithColumn("target_price")    .AsDecimal(12, 2).Nullable()
            .WithColumn("target_currency") .AsFixedLengthString(3).Nullable()
            .WithColumn("notify_any_drop") .AsBoolean().NotNullable().WithDefaultValue(false)
            // Denormalised catalogue snapshot, refreshed opportunistically on
            // read while the product still exists. Purely for display of items
            // whose product has disappeared; never treated as authoritative.
            .WithColumn("title_snapshot")  .AsString(512).NotNullable().WithDefaultValue("")
            .WithColumn("author_snapshot") .AsString(512).NotNullable().WithDefaultValue("")
            .WithColumn("image_snapshot")  .AsString(1024).Nullable()
            .WithColumn("snapshot_at")     .AsDateTimeOffset().Nullable()
            .WithColumn("created_at")      .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset)
            .WithColumn("updated_at")      .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Create.ForeignKey("fk_wishlist_items_user")
            .FromTable("wishlist_items").InSchema("web").ForeignColumn("user_id")
            .ToTable("users").InSchema("identity").PrimaryColumn("id")
            .OnDelete(Rule.Cascade);

        // Adding the same book twice is an update, not a second row.
        Create.UniqueConstraint("uq_wishlist_items_user_product")
            .OnTable("wishlist_items").WithSchema("web")
            .Columns("user_id", "product_id");

        // Drives the alert sweep: "who is watching this product?"
        Create.Index("ix_wishlist_items_product").OnTable("wishlist_items").InSchema("web")
            .OnColumn("product_id").Ascending();

        Execute.Sql("""
            CREATE TRIGGER trg_wishlist_items_updated_at
            BEFORE UPDATE ON web.wishlist_items
            FOR EACH ROW EXECUTE FUNCTION set_updated_at();
            """);
    }

    public override void Down()
    {
        Delete.Table("wishlist_items").InSchema("web");
    }
}
