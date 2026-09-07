using System.Data;
using FluentMigrator;

namespace TBS.Web.Migrations.Migrations;

/// <summary>
/// Append-only record of cookie/analytics consent decisions.
///
/// Append-only is the point: under GDPR/PECR the burden is on us to demonstrate
/// that consent was given, when, and against which policy text. Updating a row
/// in place would destroy exactly the evidence the regulation asks for, so every
/// change of mind — including withdrawal — inserts a new row and the latest row
/// per subject wins.
///
/// subject_id is the pseudonymous id carried in the consent cookie. It exists
/// for anonymous visitors, who are the majority and who must still be able to
/// grant and withdraw consent. user_id is populated only once the visitor signs
/// in, which lets a decision made anonymously be attributed later.
///
/// No IP is stored here, hashed or otherwise. A salted hash proves little in a
/// consent dispute and cannot be shown to a regulator, while still counting as
/// personal data. What actually matters is which jurisdiction applied when
/// consent was given — UK GDPR, EU GDPR, or neither — so a coarse country code
/// is recorded instead. It carries the useful signal at a fraction of the risk.
/// </summary>
[Migration(0004, "Create web.consent_records")]
public class M0004_CreateConsentRecords : Migration
{
    public override void Up()
    {
        Create.Table("consent_records").InSchema("web")
            .WithColumn("id")             .AsInt64().PrimaryKey().Identity()
            .WithColumn("subject_id")     .AsGuid().NotNullable()
            .WithColumn("user_id")        .AsGuid().Nullable()
            // Identifies the banner/policy text in force when consent was given.
            // Bumping this forces re-consent, which is required when purposes change.
            .WithColumn("policy_version") .AsString(32).NotNullable()
            // "strictly necessary" is not represented: it is exempt from consent
            // and must never be presented as optional.
            .WithColumn("analytics")      .AsBoolean().NotNullable()
            .WithColumn("marketing")      .AsBoolean().NotNullable()
            // ISO 3166-1 alpha-2, derived from IP at request time and then
            // discarded. Establishes the governing privacy regime.
            .WithColumn("country_code")   .AsFixedLengthString(2).Nullable()
            .WithColumn("user_agent")     .AsString(512).Nullable()
            .WithColumn("granted_at")     .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        // Consent survives account deletion as proof it was once given, so the
        // link is severed rather than cascaded.
        Create.ForeignKey("fk_consent_records_user")
            .FromTable("consent_records").InSchema("web").ForeignColumn("user_id")
            .ToTable("users").InSchema("identity").PrimaryColumn("id")
            .OnDelete(Rule.SetNull);

        // "Latest decision for this subject" — the hot path, read before any
        // non-essential cookie is set.
        Create.Index("ix_consent_records_subject_granted").OnTable("consent_records").InSchema("web")
            .OnColumn("subject_id").Ascending()
            .OnColumn("granted_at").Descending();
    }

    public override void Down()
    {
        Delete.Table("consent_records").InSchema("web");
    }
}
