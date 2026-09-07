using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

/// <summary>
/// Creates service_watermarks, the durable keyset cursor store shared by every
/// incremental scan. One row per watermark key.
///
/// Two changes from the legacy definition, both required by the keyset paging
/// introduced in the rebuild:
///
/// <para><b>after_id.</b> The legacy table stored only watermark_utc. That is
/// the storage-level half of audit finding 2.2: a service had nowhere to record
/// which rows at the boundary timestamp it had already consumed, so a batch
/// boundary falling inside a group of rows sharing a timestamp either skipped
/// the remainder or replayed it. PriceCollector skipped; CorrelationSync
/// compensated by rewinding its cursor five seconds on every pass. Neither
/// workaround is needed now.</para>
///
/// <para><b>No seed rows.</b> The legacy migration seeded two keys at the Unix
/// epoch so a first run would process everything. WatermarkStore.GetAsync now
/// returns Watermark.Start for an unknown key, which has the same effect
/// without requiring this migration to know every key in advance. That matters
/// because seeded keys drift: the legacy seeds named BHPriceCollector and
/// BHCorrelationSync.CatchUp, while PriceCollector has since grown separate
/// ingestion and correlation cursors. A seed that does not match what the
/// service asks for is silently useless.</para>
///
/// Keys are owned by the services that use them and listed in
/// docs/naming-conventions.md. Renaming one resets that scan to the beginning.
/// </summary>
[Migration(0018, "Create service_watermarks table")]
public class M0018_CreateServiceWatermarks : Migration
{
    public override void Up()
    {
        Create.Table("service_watermarks")
            .WithColumn("service_name") .AsString(200).PrimaryKey()
            .WithColumn("watermark_utc").AsDateTimeOffset().NotNullable()
            // Tie-breaker within a timestamp. Zero means no row at that
            // timestamp has been consumed yet.
            .WithColumn("after_id")     .AsInt64().NotNullable().WithDefaultValue(0)
            .WithColumn("updated_at")   .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Execute.Sql("""
            CREATE TRIGGER trg_service_watermarks_updated_at
            BEFORE UPDATE ON service_watermarks
            FOR EACH ROW EXECUTE FUNCTION set_updated_at();
            """);
    }

    public override void Down()
    {
        Delete.Table("service_watermarks");
    }
}
