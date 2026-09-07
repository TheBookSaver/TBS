using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

/// <summary>
/// Creates core_products: the curated, canonical book catalog that multiple merchants'
/// promoted listings (merchant_products) correlate against. Mirrors TBS.DataModel.Models.CoreProduct.
/// </summary>
[Migration(0007, "Create core_products table")]
public class M0007_CreateCoreProducts : Migration
{
    public override void Up()
    {
        Create.Table("core_products")
            .WithColumn("id")           .AsInt32().PrimaryKey().Identity()
            .WithColumn("name")         .AsString().NotNullable()
            .WithColumn("barcode")      .AsString().NotNullable().WithDefaultValue("")
            .WithColumn("brand")        .AsString().NotNullable().WithDefaultValue("")
            .WithColumn("category")     .AsString().NotNullable().WithDefaultValue("")
            .WithColumn("product_type") .AsString().NotNullable().WithDefaultValue("")
            .WithColumn("is_active")    .AsBoolean().NotNullable().WithDefaultValue(true)
            .WithColumn("created_at")   .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset)
            .WithColumn("updated_at")   .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Create.Index("ix_core_products_barcode").OnTable("core_products").OnColumn("barcode");

        Execute.Sql("""
            CREATE TRIGGER trg_core_products_updated_at
            BEFORE UPDATE ON core_products
            FOR EACH ROW EXECUTE FUNCTION set_updated_at();
            """);
    }

    public override void Down()
    {
        Delete.Table("core_products");
    }
}
