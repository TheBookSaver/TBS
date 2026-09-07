using FluentMigrator;

namespace TBS.Web.Migrations.Migrations;

/// <summary>
/// Cached ECB daily reference rates, used only to render an approximate
/// secondary price alongside the merchant's authoritative native price.
///
/// Persisted rather than held in memory so a restart does not leave the site
/// with no rates at all, and so the exact rate used to render a page can be
/// reconstructed later from its publication date.
///
/// ecb_date is the ECB's publication date, not our fetch time. The ECB
/// publishes on working days only, so a rate being a few days old over a
/// weekend or holiday is normal — the application suppresses the converted
/// figure entirely once the newest rate exceeds the configured age, rather
/// than silently showing a stale number.
/// </summary>
[Migration(0006, "Create web.fx_rates")]
public class M0006_CreateFxRates : Migration
{
    public override void Up()
    {
        Create.Table("fx_rates").InSchema("web")
            .WithColumn("id")             .AsInt64().PrimaryKey().Identity()
            .WithColumn("base_currency")  .AsFixedLengthString(3).NotNullable()
            .WithColumn("quote_currency") .AsFixedLengthString(3).NotNullable()
            // Wide scale: successive conversions on low-value items are visibly
            // wrong at fewer decimal places.
            .WithColumn("rate")           .AsDecimal(18, 8).NotNullable()
            .WithColumn("ecb_date")       .AsDate().NotNullable()
            .WithColumn("fetched_at")     .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        // Re-fetching the same publication date is an upsert, not a new row.
        Create.UniqueConstraint("uq_fx_rates_pair_date")
            .OnTable("fx_rates").WithSchema("web")
            .Columns("base_currency", "quote_currency", "ecb_date");

        // "Newest rate for this pair" on every price render.
        Create.Index("ix_fx_rates_pair_date").OnTable("fx_rates").InSchema("web")
            .OnColumn("base_currency").Ascending()
            .OnColumn("quote_currency").Ascending()
            .OnColumn("ecb_date").Descending();
    }

    public override void Down()
    {
        Delete.Table("fx_rates").InSchema("web");
    }
}
