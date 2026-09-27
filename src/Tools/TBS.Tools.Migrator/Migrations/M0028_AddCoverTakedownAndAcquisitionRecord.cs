using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

/// <summary>
/// Adds the two things the cover ingestion policy needs to be operable rather than merely
/// stated: a takedown that survives re-harvest, and a record of what was actually stored.
///
/// TAKEDOWN. Candidates are re-derived from merchant_products every cycle, so a takedown
/// expressed only by deleting files would be silently reversed on the next pass - the
/// candidate would be re-harvested and re-downloaded. The flag lives on the candidate row
/// and the harvest INSERT uses ON CONFLICT DO NOTHING, so an existing flagged row is never
/// overwritten. Acquisition additionally filters flagged rows out, so a taken-down cover is
/// never re-fetched.
///
/// ACQUISITION RECORD. core_product_cover_candidates records what merchants OFFERED.
/// core_product_covers records what we actually STORED, and from which candidate. These are
/// different questions, and only the second one can answer "which covers did we import that
/// carried copyright metadata" - which the failsafe makes a question worth asking, because
/// the pipeline is now permitted to import such covers when no clean alternative exists.
/// </summary>
[Migration(0028, "Add cover takedown flags and the stored-cover acquisition record")]
public class M0028_AddCoverTakedownAndAcquisitionRecord : Migration
{
    public override void Up()
    {
        Alter.Table("core_product_cover_candidates")
            .AddColumn("taken_down").AsBoolean().NotNullable().WithDefaultValue(false)
            .AddColumn("taken_down_at").AsDateTimeOffset().Nullable()
            .AddColumn("taken_down_reason").AsString(500).Nullable();

        // Acquisition reads candidates per product and must skip flagged rows cheaply.
        Create.Index("ix_core_product_cover_candidates_active")
            .OnTable("core_product_cover_candidates")
            .OnColumn("core_product_id").Ascending()
            .OnColumn("taken_down").Ascending()
            .OnColumn("selection_rank").Ascending();

        Create.Table("core_product_covers")
            // One stored cover per core product, so the product id is the key.
            .WithColumn("core_product_id")        .AsInt32().PrimaryKey().ForeignKey("core_products", "id")
            .WithColumn("cover_candidate_id")     .AsInt32().NotNullable().ForeignKey("core_product_cover_candidates", "id")
            .WithColumn("merchant_id")            .AsInt32().NotNullable().ForeignKey("merchants", "id")
            .WithColumn("source_url")             .AsString().NotNullable()
            // The failsafe permits importing a copyright-bearing original when no clean
            // candidate exists. This column is what makes that decision auditable afterwards.
            .WithColumn("had_copyright_metadata") .AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("metadata_bytes")         .AsInt64().NotNullable().WithDefaultValue(0)
            .WithColumn("acquired_at")            .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset)
            .WithColumn("created_at")             .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset)
            .WithColumn("updated_at")             .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        // The admin panel's primary query: covers imported despite carrying copyright data.
        Create.Index("ix_core_product_covers_copyright")
            .OnTable("core_product_covers")
            .OnColumn("had_copyright_metadata").Ascending()
            .OnColumn("acquired_at").Descending();

        Execute.Sql("""
            CREATE TRIGGER trg_core_product_covers_updated_at
            BEFORE UPDATE ON core_product_covers
            FOR EACH ROW EXECUTE FUNCTION set_updated_at();
            """);
    }

    public override void Down()
    {
        Delete.Table("core_product_covers");
        Delete.Index("ix_core_product_cover_candidates_active").OnTable("core_product_cover_candidates");
        Delete.Column("taken_down").FromTable("core_product_cover_candidates");
        Delete.Column("taken_down_at").FromTable("core_product_cover_candidates");
        Delete.Column("taken_down_reason").FromTable("core_product_cover_candidates");
    }
}
