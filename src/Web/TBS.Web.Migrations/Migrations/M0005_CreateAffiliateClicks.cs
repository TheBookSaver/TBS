using System.Data;
using FluentMigrator;

namespace TBS.Web.Migrations.Migrations;

/// <summary>
/// Durable, deduplicated record of affiliate click-outs, kept for commission
/// reconciliation.
///
/// This deliberately duplicates data also streamed to ClickHouse. The two serve
/// different masters: ClickHouse answers analytical questions cheaply but offers
/// no uniqueness guarantee and accepts inserts at-least-once, so duplicate rows
/// are possible. That is harmless for trend reporting and unacceptable for
/// arguing with an affiliate network about money. This table is the financial
/// source of truth; ClickHouse is the analytics copy.
///
/// click_id is generated server-side before the redirect and handed to the
/// merchant as the sub-id/tracking parameter, so a network's reported
/// conversion can be matched back to the exact click that produced it.
///
/// This is the one place a per-visitor IP signal is retained, because click
/// fraud is the question it answers and a country code cannot: "400 clicks from
/// one address in an hour" is exactly the pattern a network will ask about.
/// The address is never stored — only HMAC(secret, ip + salt_epoch), where the
/// secret lives in configuration and never in the database. Because IPv4 is
/// only 2^32 addresses, an unsalted hash would be trivially reversible; the
/// secret defeats that, and weekly rotation of salt_epoch caps the damage if it
/// ever leaks while also making cross-week correlation impossible by design.
/// </summary>
[Migration(0005, "Create web.affiliate_clicks")]
public class M0005_CreateAffiliateClicks : Migration
{
    public override void Up()
    {
        Create.Table("affiliate_clicks").InSchema("web")
            // Client-supplied primary key, not an identity column: the id must
            // exist before the row is written so it can travel to the merchant,
            // and it makes the insert naturally idempotent on retry.
            .WithColumn("click_id")       .AsGuid().PrimaryKey()
            .WithColumn("user_id")        .AsGuid().Nullable()
            .WithColumn("product_id")     .AsInt32().NotNullable()
            .WithColumn("merchant_id")    .AsInt32().NotNullable()
            // The offer as displayed at click time. Retained because the
            // merchant's price may move before the network reports back, and
            // reconciliation disputes hinge on what the user was actually shown.
            .WithColumn("offer_price")    .AsDecimal(12, 2).Nullable()
            .WithColumn("offer_currency") .AsFixedLengthString(3).Nullable()
            .WithColumn("ip_hash")        .AsBinary(32).Nullable()
            // Identifies which weekly salt produced ip_hash, e.g. "2026-W07".
            // Stored explicitly rather than inferred from created_at so rows
            // written either side of a rotation boundary are unambiguous.
            .WithColumn("salt_epoch")     .AsString(16).Nullable()
            .WithColumn("country_code")   .AsFixedLengthString(2).Nullable()
            .WithColumn("created_at")     .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        // Erasing an account must not erase the financial record; the personal
        // link is dropped instead.
        Create.ForeignKey("fk_affiliate_clicks_user")
            .FromTable("affiliate_clicks").InSchema("web").ForeignColumn("user_id")
            .ToTable("users").InSchema("identity").PrimaryColumn("id")
            .OnDelete(Rule.SetNull);

        // Reconciliation is always scoped to one merchant over one period.
        Create.Index("ix_affiliate_clicks_merchant_created").OnTable("affiliate_clicks").InSchema("web")
            .OnColumn("merchant_id").Ascending()
            .OnColumn("created_at").Descending();

        // Click-fraud sweep: repeated clicks from one address within a salt window.
        Create.Index("ix_affiliate_clicks_iphash_created").OnTable("affiliate_clicks").InSchema("web")
            .OnColumn("ip_hash").Ascending()
            .OnColumn("created_at").Descending();
    }

    public override void Down()
    {
        Delete.Table("affiliate_clicks").InSchema("web");
    }
}
