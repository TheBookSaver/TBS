using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

/// <summary>
/// Creates the contributor tables consumed by the contributor extractor, which mines the
/// product_detail_json blob on merchant_products for Author/Translator/Editor/Illustrator/Narrator
/// values that Google's feed schema has no dedicated fields for (see XmlFeedParser.BuildProductDetailJson).
///
/// Identity model - deliberately name-level, NOT person-level, in this phase:
///   contributor_aliases.normalised_alias is globally unique, so two different people who share a
///   normalised name collapse into one contributor row. Feed data carries no birth dates and no
///   authority identifiers, so there is no signal available to separate them. The alternative -
///   creating a fresh contributor per (merchant, name) pair - would fragment every author across
///   merchants and make author pages useless, which is the worse failure.
///   Every alias and every product link records source_merchant_id and a timestamp so a later
///   OpenLibrary/VIAF anchoring pass can split an over-merged cluster without losing provenance.
///   Until that pass exists, contributors must not back an indexable landing page.
///
/// Role vocabulary lives in contributor_role_mappings rather than in code because merchants name
/// these attributes inconsistently ("Author", "Authors", "Writer"), and a new merchant must be
/// accommodated by an operator in TBS.Admin rather than by a deploy. Same rationale as
/// promotion_rules and correlation_algorithms.
///
/// Contributors attach to core_products, not to merchant_products: a contributor is a fact about
/// the book, not about one merchant's listing of it. Only correlated listings are therefore
/// processed (correlation_status 1=AutoCorrelated or 2=ApprovedByOperator).
/// </summary>
[Migration(0026, "Create contributor tables and seed role mappings")]
public class M0026_CreateContributors : Migration
{
    public override void Up()
    {
        // 0=Unknown, 1=Person, 2=Organisation - see TBS.DataModel.Models.Contributor.ContributorKind
        Create.Table("contributors")
            .WithColumn("id")              .AsInt32().PrimaryKey().Identity()
            .WithColumn("canonical_name")  .AsString().NotNullable()
            .WithColumn("normalised_name") .AsString().NotNullable()
            .WithColumn("kind")            .AsInt16().NotNullable().WithDefaultValue(0)

            // Authority identifiers - all null until the OpenLibrary/VIAF anchoring pass exists.
            .WithColumn("openlibrary_key") .AsString().Nullable()
            .WithColumn("viaf_id")         .AsString().Nullable()
            .WithColumn("isni")            .AsString().Nullable()

            // Manual gate, mirroring core_products.is_active. Never set by automated extraction.
            .WithColumn("is_active")       .AsBoolean().NotNullable().WithDefaultValue(true)
            .WithColumn("created_at")      .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset)
            .WithColumn("updated_at")      .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Create.UniqueConstraint("uq_contributors_normalised_name")
            .OnTable("contributors").Column("normalised_name");

        Execute.Sql("""
            CREATE TRIGGER trg_contributors_updated_at
            BEFORE UPDATE ON contributors
            FOR EACH ROW EXECUTE FUNCTION set_updated_at();
            """);

        // Every distinct surface form ever seen for a contributor. Retained rather than discarded:
        // aliases are the matching keys for future feed pulls, and they are search surface
        // (a visitor searching "Dostoevsky" and one searching "Dostoyevsky" want the same page).
        Create.Table("contributor_aliases")
            .WithColumn("id")                 .AsInt32().PrimaryKey().Identity()
            .WithColumn("contributor_id")     .AsInt32().NotNullable().ForeignKey("contributors", "id").OnDelete(System.Data.Rule.Cascade)
            .WithColumn("alias")              .AsString().NotNullable()
            .WithColumn("normalised_alias")   .AsString().NotNullable()
            .WithColumn("source_merchant_id") .AsInt32().Nullable().ForeignKey("merchants", "id").OnDelete(System.Data.Rule.SetNull)
            .WithColumn("times_seen")         .AsInt32().NotNullable().WithDefaultValue(1)
            .WithColumn("created_at")         .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        // Globally unique, not unique-per-contributor: this constraint IS the name-level identity
        // decision described in the class remarks. Dropping it later is how person-level identity
        // gets introduced.
        Create.UniqueConstraint("uq_contributor_aliases_normalised")
            .OnTable("contributor_aliases").Column("normalised_alias");

        Create.Index("ix_contributor_aliases_contributor")
            .OnTable("contributor_aliases").OnColumn("contributor_id");

        // 1=Author, 2=Translator, 3=Editor, 4=Illustrator, 5=Narrator
        // - see TBS.DataModel.Models.Contributor.ContributorRole
        Create.Table("product_contributors")
            .WithColumn("core_product_id")    .AsInt32().NotNullable().ForeignKey("core_products", "id").OnDelete(System.Data.Rule.Cascade)
            .WithColumn("contributor_id")     .AsInt32().NotNullable().ForeignKey("contributors", "id").OnDelete(System.Data.Rule.Cascade)
            .WithColumn("role")               .AsInt16().NotNullable()

            // Feed order within a role, so "Pevear & Volokhonsky" renders in the printed order
            // rather than in whatever order the upsert happened to run.
            .WithColumn("position")           .AsInt16().NotNullable().WithDefaultValue(0)

            // Which merchant asserted this. Kept for provenance: if one merchant's feed proves
            // unreliable its assertions can be identified and removed.
            .WithColumn("source_merchant_id") .AsInt32().Nullable().ForeignKey("merchants", "id").OnDelete(System.Data.Rule.SetNull)
            .WithColumn("created_at")         .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Create.PrimaryKey("pk_product_contributors")
            .OnTable("product_contributors")
            .Columns("core_product_id", "contributor_id", "role");

        // Drives the eventual "all books by this contributor" query.
        Create.Index("ix_product_contributors_contributor_role")
            .OnTable("product_contributors")
            .OnColumn("contributor_id").Ascending()
            .OnColumn("role").Ascending();

        Create.Table("contributor_role_mappings")
            .WithColumn("id")                        .AsInt32().PrimaryKey().Identity()
            .WithColumn("attribute_key")             .AsString().NotNullable()
            .WithColumn("normalised_attribute_key")  .AsString().NotNullable()
            .WithColumn("role")                      .AsInt16().NotNullable()
            .WithColumn("is_active")                 .AsBoolean().NotNullable().WithDefaultValue(true)
            .WithColumn("created_at")                .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Create.UniqueConstraint("uq_contributor_role_mappings_key")
            .OnTable("contributor_role_mappings").Column("normalised_attribute_key");

        // Extraction refuses ambiguous input rather than guessing (a wrong canonical name is
        // permanent and visible). Refusals land here so they are countable and reviewable instead
        // of vanishing into a log file.
        Create.Table("contributor_extraction_issues")
            .WithColumn("id")                  .AsInt64().PrimaryKey().Identity()
            .WithColumn("merchant_product_id") .AsInt64().NotNullable().ForeignKey("merchant_products", "id").OnDelete(System.Data.Rule.Cascade)
            .WithColumn("core_product_id")     .AsInt32().Nullable().ForeignKey("core_products", "id").OnDelete(System.Data.Rule.SetNull)
            .WithColumn("attribute_key")       .AsString().NotNullable()
            .WithColumn("raw_value")           .AsString().Nullable()

            // 0=UnmappedAttributeKey, 1=UnparseableName, 2=AmbiguousSeparator, 3=EmptyAfterNormalisation
            // - see TBS.DataModel.Models.Contributor.ContributorExtractionIssueReason
            .WithColumn("reason")              .AsInt16().NotNullable()
            .WithColumn("detail")              .AsString().Nullable()
            .WithColumn("is_resolved")         .AsBoolean().NotNullable().WithDefaultValue(false)
            .WithColumn("created_at")          .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Create.Index("ix_contributor_extraction_issues_reason")
            .OnTable("contributor_extraction_issues")
            .OnColumn("is_resolved").Ascending()
            .OnColumn("reason").Ascending();

        SeedRoleMappings();
    }

    /// <summary>
    /// Seeds the attribute keys observed in current feeds. Operators are expected to add merchant
    /// specific variants; unmapped keys are recorded as UnmappedAttributeKey issues rather than
    /// silently ignored, which is how new variants get discovered.
    /// </summary>
    private void SeedRoleMappings()
    {
        (string Key, short Role)[] mappings =
        [
            ("Author",       1), ("Authors",       1), ("Writer",       1), ("Written by",     1),
            ("Translator",   2), ("Translators",   2), ("Translated by", 2),
            ("Editor",       3), ("Editors",       3), ("Edited by",     3),
            ("Illustrator",  4), ("Illustrators",  4), ("Illustrated by", 4),
            ("Narrator",     5), ("Narrators",     5), ("Read by",       5),
        ];

        foreach (var (key, role) in mappings)
        {
            Insert.IntoTable("contributor_role_mappings").Row(new
            {
                attribute_key            = key,
                normalised_attribute_key = key.ToLowerInvariant(),
                role,
                is_active                = true,
            });
        }
    }

    public override void Down()
    {
        Delete.Table("contributor_extraction_issues");
        Delete.Table("contributor_role_mappings");
        Delete.Table("product_contributors");
        Delete.Table("contributor_aliases");
        Delete.Table("contributors");
    }
}
