using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

/// <summary>
/// Changes the default currency on merchant_products from TRY to GBP.
///
/// The Turkish Lira default dates from the Idefix test feed. The launch
/// markets are Ireland and the UK, so a row arriving without a currency would
/// otherwise be labelled Turkish Lira — and 12.99 TRY is a perfectly plausible
/// looking number, so it renders as a real price rather than failing visibly.
/// On a price comparison site that is the worst kind of defect: silent,
/// believable and wrong.
///
/// Applied as a new migration rather than by editing M0008, which has already
/// run against existing databases and would therefore never re-execute.
///
/// The default only affects rows inserted without an explicit currency. The
/// feed parser sets it from the feed where present, so this is the fallback
/// path, not the normal one. Existing rows are left untouched: they came from
/// Turkish test data and should be cleared with the rest of it rather than
/// silently relabelled as sterling, which would invent prices that were never
/// quoted.
/// </summary>
[Migration(0025, "Default merchant_products.currency to GBP")]
public class M0025_DefaultCurrencyGbp : Migration
{
    public override void Up()
    {
        Execute.Sql("""
            ALTER TABLE merchant_products
            ALTER COLUMN currency SET DEFAULT 'GBP';
            """);
    }

    public override void Down()
    {
        Execute.Sql("""
            ALTER TABLE merchant_products
            ALTER COLUMN currency SET DEFAULT 'TRY';
            """);
    }
}
