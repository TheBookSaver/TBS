using System.Data;
using System.Text.Json;
using FluentMigrator;
using Npgsql;

namespace TBS.Tools.Migrator.Migrations;

[Migration(0003, "Create merchant_feeds table and migrate existing feed_url/feed_active data")]
public class M0003_CreateMerchantFeeds : Migration
{
    public override void Up()
    {
        Create.Table("merchant_feeds")
            .WithColumn("id")           .AsInt32().PrimaryKey().Identity()
            .WithColumn("merchant_id")  .AsInt32().NotNullable().ForeignKey("merchants", "id").OnDelete(System.Data.Rule.Cascade)
            .WithColumn("name")         .AsString().Nullable()
            .WithColumn("base_url")     .AsString().NotNullable()
            .WithColumn("original_url") .AsString().NotNullable()
            .WithColumn("format")       .AsString().Nullable()
            .WithColumn("is_active")    .AsBoolean().NotNullable().WithDefaultValue(true)
            .WithColumn("settings")     .AsCustom("JSONB").NotNullable().WithDefaultValue("{}")
            .WithColumn("created_at")   .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset)
            .WithColumn("updated_at")   .AsDateTimeOffset().NotNullable().WithDefault(SystemMethods.CurrentDateTimeOffset);

        Create.Index("ix_merchant_feeds_merchant_id").OnTable("merchant_feeds").OnColumn("merchant_id");

        Execute.Sql("""
            CREATE TRIGGER trg_merchant_feeds_updated_at
            BEFORE UPDATE ON merchant_feeds
            FOR EACH ROW EXECUTE FUNCTION set_updated_at();
            """);

        Execute.WithConnection(MigrateExistingFeedUrls);

        Delete.Column("feed_url").FromTable("merchants");
        Delete.Column("feed_active").FromTable("merchants");
    }

    private static void MigrateExistingFeedUrls(IDbConnection connection, IDbTransaction transaction)
    {
        var npgsqlConnection = (NpgsqlConnection)connection;

        using var selectCmd = npgsqlConnection.CreateCommand();
        selectCmd.Transaction = (Npgsql.NpgsqlTransaction)transaction;
        selectCmd.CommandText = "SELECT id, name, feed_url, feed_active FROM merchants WHERE feed_url IS NOT NULL AND feed_url <> ''";

        var rows = new List<(int Id, string Name, string FeedUrl, bool FeedActive)>();
        using (var reader = selectCmd.ExecuteReader())
        {
            while (reader.Read())
                rows.Add((reader.GetInt32(0), reader.GetString(1), reader.GetString(2), reader.GetBoolean(3)));
        }

        foreach (var row in rows)
        {
            var (baseUrl, settings) = ParseUrl(row.FeedUrl);

            using var insertCmd = npgsqlConnection.CreateCommand();
            insertCmd.Transaction = (Npgsql.NpgsqlTransaction)transaction;
            insertCmd.CommandText = """
                INSERT INTO merchant_feeds (merchant_id, name, base_url, original_url, is_active, settings)
                VALUES (@merchantId, @name, @baseUrl, @originalUrl, @isActive, @settings::jsonb)
                """;
            insertCmd.Parameters.AddWithValue("merchantId", row.Id);
            insertCmd.Parameters.AddWithValue("name", $"{row.Name} - Primary Feed");
            insertCmd.Parameters.AddWithValue("baseUrl", baseUrl);
            insertCmd.Parameters.AddWithValue("originalUrl", row.FeedUrl);
            insertCmd.Parameters.AddWithValue("isActive", row.FeedActive);
            insertCmd.Parameters.AddWithValue("settings", JsonSerializer.Serialize(settings));
            insertCmd.ExecuteNonQuery();
        }
    }

    private static (string BaseUrl, Dictionary<string, string> Settings) ParseUrl(string url)
    {
        var settings = new Dictionary<string, string>();
        string baseUrl;

        if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            baseUrl = uri.GetLeftPart(UriPartial.Path);
            var query = uri.Query.TrimStart('?');
            foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var idx = pair.IndexOf('=');
                var key = idx >= 0 ? pair[..idx] : pair;
                var value = idx >= 0 ? pair[(idx + 1)..] : string.Empty;
                settings[Uri.UnescapeDataString(key)] = Uri.UnescapeDataString(value);
            }
        }
        else
        {
            baseUrl = url;
        }

        return (baseUrl, settings);
    }

    public override void Down()
    {
        Create.Column("feed_url").OnTable("merchants").AsString().Nullable();
        Create.Column("feed_active").OnTable("merchants").AsBoolean().NotNullable().WithDefaultValue(true);

        Execute.Sql("""
            UPDATE merchants m
            SET feed_url = f.original_url, feed_active = f.is_active
            FROM merchant_feeds f
            WHERE f.merchant_id = m.id;
            """);

        Delete.Table("merchant_feeds");
    }
}
