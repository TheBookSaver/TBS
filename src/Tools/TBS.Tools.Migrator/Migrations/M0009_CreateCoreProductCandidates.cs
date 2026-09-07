using FluentMigrator;

namespace TBS.Tools.Migrator.Migrations;

/// <summary>
/// Creates core_product_candidates: a staging area for tentative book matches in the "ambiguous
/// middle zone" (see CorrelationEngine.DecideAsync / CorrelationDecisionType.Queue). Kept separate
/// from core_products so downstream consumers (Elasticsearch sync, public API) that query
/// core_products directly never risk exposing unconfirmed data. Candidates are promoted to a real
/// CoreProduct either automatically (FilterSettings.CandidateAutoPromoteMerchantCount) or via
/// manual operator approval.
/// </summary>
[Migration(0009, "Create core_product_candidates and link merchant_products to it")]
public class M0009_CreateCoreProductCandidates : Migration
{
    public override void Up()
    {
        Create.Table("core_product_candidates")
            .WithColumn("id")                          .AsInt32().PrimaryKey().Identity()
            .WithColumn("title")                        .AsString().NotNullable()
            .WithColumn("isbn13")                         .AsString().Nullable()
            .WithColumn("publisher")                       .AsString().Nullable()
            .WithColumn("category")                         .AsString().Nullable()
            .WithColumn("cover_image_url")                   .AsString().Nullable()
            .WithColumn("description")                        .AsString().Nullable()
            .WithColumn("contributing_merchant_count")          .AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("status")                                 .AsInt16().NotNullable().WithDefaultValue(0)
            .WithColumn("created_at")                              .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset)
            .WithColumn("updated_at")                               .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Create.Index("ix_core_product_candidates_isbn13").OnTable("core_product_candidates").OnColumn("isbn13");
        Create.Index("ix_core_product_candidates_status").OnTable("core_product_candidates").OnColumn("status");

        Execute.Sql("""
            CREATE TRIGGER trg_core_product_candidates_updated_at
            BEFORE UPDATE ON core_product_candidates
            FOR EACH ROW EXECUTE FUNCTION set_updated_at();
            """);

        Alter.Table("merchant_products")
            .AddColumn("candidate_core_product_id").AsInt32().Nullable()
                .ForeignKey("core_product_candidates", "id");

        Create.Index("ix_merchant_products_candidate_core_product_id")
            .OnTable("merchant_products").OnColumn("candidate_core_product_id");
    }

    public override void Down()
    {
        Delete.Index("ix_merchant_products_candidate_core_product_id").OnTable("merchant_products");
        Delete.ForeignKey().FromTable("merchant_products").ForeignColumn("candidate_core_product_id")
            .ToTable("core_product_candidates").PrimaryColumn("id");
        Delete.Column("candidate_core_product_id").FromTable("merchant_products");
        Delete.Table("core_product_candidates");
    }
}
