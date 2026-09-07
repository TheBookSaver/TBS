using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

/// <summary>
/// Creates the correlation_algorithms table: a configurable registry of correlation
/// algorithms with per-algorithm settings stored as JSONB. Each algorithm is tried in
/// execution_order; unresolved listings from one algorithm flow to the next.
///
/// Seeded algorithms:
///   BarcodeExact (order 1): batch ISBN/EAN lookup, name confidence gate, conflict action
///   FuzzyMatch   (order 2): parallel fuzzy scoring on title + brand + category
/// </summary>
[Migration(0020, "Create correlation_algorithms table with BarcodeExact and FuzzyMatch seeds")]
public class M0020_CreateCorrelationAlgorithms : Migration
{
    public override void Up()
    {
        Create.Table("correlation_algorithms")
            .WithColumn("id")              .AsInt32().PrimaryKey().Identity()
            .WithColumn("name")            .AsString(100).NotNullable().Unique()
            .WithColumn("is_enabled")      .AsBoolean().NotNullable().WithDefaultValue(true)
            .WithColumn("execution_order") .AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("description")     .AsString(500).Nullable()
            .WithColumn("settings_json")   .AsCustom("JSONB").NotNullable().WithDefaultValue("{}")
            .WithColumn("created_at")      .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset)
            .WithColumn("updated_at")      .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Execute.Sql("""
            CREATE TRIGGER trg_correlation_algorithms_updated_at
            BEFORE UPDATE ON correlation_algorithms
            FOR EACH ROW EXECUTE FUNCTION set_updated_at();
            """);

        // Seed BarcodeExact — handles books with valid ISBN-10/13
        Execute.Sql("""
            INSERT INTO correlation_algorithms (name, is_enabled, execution_order, description, settings_json)
            VALUES (
                'BarcodeExact',
                true,
                1,
                'Batch exact-match lookup by GTIN/barcode. Fast and definitive for books with valid ISBNs.',
                '{
                    "batch_size": 500,
                    "min_name_confidence": 0.35,
                    "barcode_conflict_action": "Queue"
                }'::jsonb
            );
            """);

        // Seed FuzzyMatch — fallback for products without barcodes or with dirty barcodes
        Execute.Sql("""
            INSERT INTO correlation_algorithms (name, is_enabled, execution_order, description, settings_json)
            VALUES (
                'FuzzyMatch',
                true,
                2,
                'Fuzzy scoring on title + brand + category for listings without a valid barcode match.',
                '{
                    "max_candidates": 200,
                    "concurrency": 10,
                    "name_weight": 0.50,
                    "brand_weight": 0.30,
                    "category_weight": 0.20,
                    "ambiguity_delta": 0.05
                }'::jsonb
            );
            """);
    }

    public override void Down()
    {
        Delete.Table("correlation_algorithms");
    }
}
