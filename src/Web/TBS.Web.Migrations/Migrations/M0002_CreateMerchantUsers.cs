using System.Data;
using FluentMigrator;

namespace TBS.Web.Migrations.Migrations;

/// <summary>
/// Links an Identity user to a merchant, granting access to the merchant panel.
///
/// merchant_id references merchants.id in the *operational* database. That is a
/// different instance, so no foreign key is possible and none is implied: the
/// application must tolerate a merchant_id whose merchant has been removed.
///
/// This table is the authorisation boundary for merchant data. Every merchant
/// panel query must filter by a merchant_id proven to belong to the calling
/// user via this table — never by a merchant_id taken from the request.
/// </summary>
[Migration(0002, "Create web.merchant_users")]
public class M0002_CreateMerchantUsers : Migration
{
    public override void Up()
    {
        Create.Table("merchant_users").InSchema("web")
            .WithColumn("id")          .AsInt32().PrimaryKey().Identity()
            .WithColumn("user_id")     .AsGuid().NotNullable()
            .WithColumn("merchant_id") .AsInt32().NotNullable()
            // owner | manager | viewer. Kept as text rather than an enum type so
            // adding a role does not require a migration on a hot table.
            .WithColumn("role")        .AsString(32).NotNullable().WithDefaultValue("viewer")
            .WithColumn("created_at")  .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset)
            .WithColumn("updated_at")  .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Create.ForeignKey("fk_merchant_users_user")
            .FromTable("merchant_users").InSchema("web").ForeignColumn("user_id")
            .ToTable("users").InSchema("identity").PrimaryColumn("id")
            .OnDelete(Rule.Cascade);

        // A user holds at most one role per merchant.
        Create.UniqueConstraint("uq_merchant_users_user_merchant")
            .OnTable("merchant_users").WithSchema("web")
            .Columns("user_id", "merchant_id");

        // Supports "which merchants may this user administer?" on every request.
        Create.Index("ix_merchant_users_user").OnTable("merchant_users").InSchema("web")
            .OnColumn("user_id").Ascending();

        Execute.Sql("""
            CREATE TRIGGER trg_merchant_users_updated_at
            BEFORE UPDATE ON web.merchant_users
            FOR EACH ROW EXECUTE FUNCTION set_updated_at();
            """);
    }

    public override void Down()
    {
        Delete.Table("merchant_users").InSchema("web");
    }
}
