using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

/// <summary>
/// Seeds AllowedCondition and AllowedAvailability as inactive general rules.
/// They are seeded inactive because:
///   - AllowedCondition: enable when you confirm all feeds populate the condition field.
///     Null/empty condition always passes even when enabled (only explicit mismatches rejected).
///   - AllowedAvailability: enable only after confirming the feed reliably sends availability.
///     Null/empty availability always passes even when enabled.
/// Both can be activated via TBS.Admin Promotion Rules screen.
/// </summary>
[Migration(0023, "Seed AllowedCondition and AllowedAvailability as inactive general rules")]
public class M0023_SeedConditionAndAvailabilityRules : Migration
{
    public override void Up()
    {
        Insert.IntoTable("promotion_rules").Row(new
        {
            name          = "Product condition must be new",
            kind          = "AllowedCondition",
            include       = true,
            text_value    = "new",
            numeric_value = (int?)null,
            is_active     = false,  // inactive until confirmed feed sends this field
        });

        Insert.IntoTable("promotion_rules").Row(new
        {
            name          = "Product must be in stock",
            kind          = "AllowedAvailability",
            include       = true,
            text_value    = "in stock",
            numeric_value = (int?)null,
            is_active     = false,  // inactive until confirmed feed sends this field reliably
        });
    }

    public override void Down()
    {
        Delete.FromTable("promotion_rules").Row(new { name = "Product condition must be new" });
        Delete.FromTable("promotion_rules").Row(new { name = "Product must be in stock" });
    }
}
