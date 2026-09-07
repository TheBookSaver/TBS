using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

/// <summary>
/// Seeds two general promotion rules (no merchant/feed assignments → apply to all):
///   HasTitle  — product must have a non-empty title. Rejects incomplete feed data
///               where the title field failed to parse (e.g. wrong XML namespace mapping).
///   MinPrice  — product price must be greater than 0. Rejects feed errors where price
///               defaults to zero due to a missing or unparseable price field.
/// These are general rules rather than hardcoded guards so operators can see them in
/// TBS.Admin, understand why products are rejected, and adjust NumericValue for MinPrice
/// if needed (e.g. set minimum price to 1.00 TRY).
/// </summary>
[Migration(0022, "Seed HasTitle and MinPrice as general promotion rules")]
public class M0022_SeedGeneralPromotionRules : Migration
{
    public override void Up()
    {
        Insert.IntoTable("promotion_rules").Row(new
        {
            name          = "Product must have a title",
            kind          = "HasTitle",
            include       = true,
            text_value    = (string?)null,
            numeric_value = (int?)null,
            is_active     = true,
        });

        Insert.IntoTable("promotion_rules").Row(new
        {
            name          = "Product price must be greater than 0",
            kind          = "MinPrice",
            include       = true,
            text_value    = (string?)null,
            numeric_value = 0,
            is_active     = true,
        });
    }

    public override void Down()
    {
        Delete.FromTable("promotion_rules").Row(new { name = "Product must have a title" });
        Delete.FromTable("promotion_rules").Row(new { name = "Product price must be greater than 0" });
    }
}
