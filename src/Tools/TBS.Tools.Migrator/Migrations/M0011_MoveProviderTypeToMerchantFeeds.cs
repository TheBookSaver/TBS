using System.Data;
using FluentMigrator;
using Npgsql;

namespace TBS.Tools.Migrator.Migrations;

[Migration(0011, "Move provider_type from merchants to merchant_feeds")]
public class M0011_MoveProviderTypeToMerchantFeeds : Migration
{
    public override void Up()
    {
        Alter.Table("merchant_feeds")
            .AddColumn("provider_type").AsString().NotNullable().WithDefaultValue("GenericCsv");

        Execute.WithConnection(CopyProviderTypeToFeeds);

        Delete.Index("ix_merchants_provider_type").OnTable("merchants");
        Delete.Column("provider_type").FromTable("merchants");
    }

    private static void CopyProviderTypeToFeeds(IDbConnection connection, IDbTransaction transaction)
    {
        var npgsqlConnection = (NpgsqlConnection)connection;

        using var updateCmd = npgsqlConnection.CreateCommand();
        updateCmd.Transaction = (NpgsqlTransaction)transaction;
        updateCmd.CommandText = """
            UPDATE merchant_feeds f
            SET provider_type = m.provider_type
            FROM merchants m
            WHERE f.merchant_id = m.id
            """;
        updateCmd.ExecuteNonQuery();
    }

    public override void Down()
    {
        Create.Column("provider_type").OnTable("merchants").AsString().NotNullable().WithDefaultValue("GenericCsv");
        Create.Index("ix_merchants_provider_type").OnTable("merchants").OnColumn("provider_type");

        Execute.Sql("""
            UPDATE merchants m
            SET provider_type = f.provider_type
            FROM merchant_feeds f
            WHERE f.merchant_id = m.id AND f.is_active = TRUE;
            """);

        Delete.Column("provider_type").FromTable("merchant_feeds");
    }
}
