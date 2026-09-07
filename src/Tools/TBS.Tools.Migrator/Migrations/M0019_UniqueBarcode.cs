using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

/// <summary>
/// Adds a UNIQUE constraint on core_products.barcode to prevent duplicate CoreProducts
/// for the same ISBN/EAN, even under concurrent correlation runs or multi-threaded processing.
/// Empty string barcodes are allowed to repeat (products with no barcode) — the constraint
/// only prevents two non-empty barcodes from being identical.
/// </summary>
[Migration(0019, "Add UNIQUE constraint on core_products.barcode (non-empty)")]
public class M0019_UniqueBarcode : Migration
{
    public override void Up()
    {
        // Partial unique index: only enforces uniqueness for non-empty barcodes.
        // Products with barcode='' (no barcode known) can coexist freely.
        Execute.Sql("""
            CREATE UNIQUE INDEX uq_core_products_barcode_nonempty
            ON core_products (barcode)
            WHERE barcode <> '';
            """);
    }

    public override void Down()
    {
        Execute.Sql("DROP INDEX IF EXISTS uq_core_products_barcode_nonempty;");
    }
}
