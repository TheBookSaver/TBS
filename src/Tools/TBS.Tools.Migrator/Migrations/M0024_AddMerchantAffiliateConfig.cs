using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

/// <summary>
/// Adds per-merchant affiliate link configuration.
///
/// Feed-supplied affiliate URLs arrive with unfilled placeholders (e.g.
/// {transaction_id}, {affiliate_name}), so every outbound click currently sends the
/// literal placeholder text to the network and conversions cannot be attributed back.
///
/// Rather than pre-baking a finished URL into every price row — which would break
/// whenever campaign credentials or the network's redirector domain change — we store
/// a template here and assemble the final URL at click time in TBS.Services.CoreApi's /out endpoint.
///
/// affiliate_sub_id_param is deliberately configurable: networks differ on which
/// parameter they echo back in conversion reports (pfx, sub1, aff_sub, utm_term...).
/// Gelir Ortakları's feed currently populates both 'pfx' and 'utm_term' with
/// {transaction_id}, and which one they actually report on is unconfirmed. Keeping it
/// as data means correcting it later is a settings change, not a code change.
/// </summary>
[Migration(0024, "Add affiliate link template configuration to merchants")]
public class M0024_AddMerchantAffiliateConfig : Migration
{
    public override void Up()
    {
        Alter.Table("merchants")
            // Full affiliate URL template. Supported placeholders:
            //   {url}            - URL-encoded merchant destination
            //   {transaction_id} - our click id, for conversion reconciliation
            //   {affiliate_name} - our publisher name
            // Null means "use the feed-supplied link as-is".
            .AddColumn("affiliate_url_template").AsString().Nullable()
            // Query-string parameter the network echoes back as the sub-ID.
            .AddColumn("affiliate_sub_id_param").AsString(64).Nullable();
    }

    public override void Down()
    {
        Delete.Column("affiliate_url_template").FromTable("merchants");
        Delete.Column("affiliate_sub_id_param").FromTable("merchants");
    }
}
