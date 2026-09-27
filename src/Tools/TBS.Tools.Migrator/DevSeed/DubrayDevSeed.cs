using Npgsql;

namespace TBS.Tools.Migrator.DevSeed;

/// <summary>
/// Seeds a local development database with the Dubray Books fiction catalogue.
///
/// DEVELOPMENT ONLY. This is deliberately NOT a FluentMigrator migration: migrations run in
/// every environment, and sample merchant data has no business reaching production. It runs
/// only when --seed-dev is passed explicitly.
///
/// PROVENANCE OF THIS DATA. Titles, authors, ISBN-13s, prices and cover image URLs were read
/// from https://www.dubraybooks.ie/category/fiction on one occasion. They are NOT from a feed
/// Dubray publishes, and the prices are a point-in-time snapshot that will drift out of date.
/// That is acceptable for a local pipeline exercise and is not acceptable on a customer-facing
/// site, which is why no merchant_feeds row is created: nothing here should be mistaken for a
/// live merchant integration.
///
/// Idempotent - safe to run repeatedly. Existing rows are matched on their natural keys rather
/// than relying on constraint names, which differ between the tables involved.
/// </summary>
internal static class DubrayDevSeed
{
    private const string MerchantName = "Dubray Books (dev seed)";

    private sealed record Book(
        string Isbn, string Title, string Author, decimal Price, string Availability, string? ImageLink);

    private static readonly Book[] Books =
    [
        new("9780241746035", "We Chase Shadows", "Richard Osman", 16.99m, "in stock",
            "https://media.dubraybooks.ie/asset/30271f16-804d-4424-b5f1-80cb5b4af414/9780241746035_5643525576.png"),
        new("9781784746650", "Switzy", "Emma Cline", 17.99m, "in stock",
            "https://media.dubraybooks.ie/asset/1af7c673-edab-46a0-a116-b20958969320/9781784746650_5643529796.jpg"),
        new("9780008702564", "Taipei Story", "R. F. Kuang", 16.99m, "in stock",
            "https://media.dubraybooks.ie/m/1b343cb573c2afb3/original/9780008702564_5641172328.jpg"),
        new("9781804272596", "Primeval and Other Times", "Olga Tokarczuk", 16.99m, "in stock",
            "https://media.dubraybooks.ie/asset/9261695a-583f-45e9-acfa-ae9ee4f87f59/9781804272596_5643129036.jpg"),
        new("9781529937831", "Our Noble Selves", "Kate Atkinson", 16.99m, "in stock",
            "https://media.dubraybooks.ie/asset/30276e23-1405-4996-b534-4c3bf29627ae/9781529937831_5643522721.jpg"),
        new("9781803366784", "Strange Is the Light", "Sarah Maria Griffin", 12.99m, "in stock",
            "https://media.dubraybooks.ie/asset/17d2f06a-4d5d-413c-bed4-e44bc554a36a/9781803366784_5643010439.jpg"),
        new("9780241700914", "Big Little Truths", "Liane Moriarty", 17.99m, "in stock",
            "https://media.dubraybooks.ie/m/55beb3cffa41ecdc/original/9780241700914_5641309547.jpg"),
        new("9780008555788", "Not a Word", "Linwood Barclay", 17.99m, "in stock",
            "https://media.dubraybooks.ie/asset/8af41b89-6882-4af8-81d5-d35b27ebb1ac/9780008555788_5643441120.jpg"),
        new("9781529154429", "Agrippa", "Robert Harris", 16.99m, "in stock",
            "https://media.dubraybooks.ie/asset/124a70ae-1193-4ca1-a48d-b7270338dca1/9781529154429-2.jpg"),
        new("9781037418525", "The Bridge", "Colm Tóibín", 12.99m, "in stock",
            "https://media.dubraybooks.ie/asset/4bb4025d-2d29-4c87-bb9c-f923a5655b45/9781037418525_5642517680.jpg"),
        new("9780571378456", "The Newer World", "Sebastian Barry", 15.99m, "in stock",
            "https://media.dubraybooks.ie/asset/196517b8-5d89-44ad-83dc-1f9fd253e0dd/9780571378456.jpg"),
        new("9780241714416", "The Disappearers", "Marlon James", 18.99m, "in stock",
            "https://media.dubraybooks.ie/asset/8b35de93-fcb6-4ff6-b352-791f3917b5d3/9780241714416_5643529086.jpg"),
        // No cover: exercises the "ingests fine, never reaches the image pipeline" path.
        new("9781037200083", "A Court of Splintered Harmony", "Sarah J. Maas", 16.99m, "preorder", null),
    ];

    public static async Task RunAsync(string connectionString, CancellationToken ct = default)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync(ct);

        var merchantId = await UpsertMerchantAsync(conn, ct);
        Console.WriteLine($"  merchant '{MerchantName}' id={merchantId}");

        var correlated = 0;
        foreach (var book in Books)
        {
            var coreProductId = await UpsertCoreProductAsync(conn, book, ct);
            await UpsertMerchantProductAsync(conn, merchantId, coreProductId, book, ct);
            correlated++;
        }

        Console.WriteLine($"  {correlated} core_products and merchant_products seeded (correlated)");
        Console.WriteLine($"  {Books.Count(b => b.ImageLink is not null)} carry a cover image URL");
        Console.WriteLine();
        Console.WriteLine("  No merchant_feeds row was created: this data did not come from a feed.");
        Console.WriteLine("  Run TBS.Services.Images next - it harvests cover candidates from merchant_products.");
    }

    private static async Task<int> UpsertMerchantAsync(NpgsqlConnection conn, CancellationToken ct)
    {
        const string select = "SELECT id FROM merchants WHERE name = @name";
        await using (var find = new NpgsqlCommand(select, conn))
        {
            find.Parameters.AddWithValue("name", MerchantName);
            if (await find.ExecuteScalarAsync(ct) is int existing)
                return existing;
        }

        // cover_rehosting_permitted is TRUE here only because this is a local exercise of the
        // image pipeline. In any real environment that flag records a merchant agreement and
        // must not be set without one.
        const string insert = """
            INSERT INTO merchants (name, website_url, countries, scraping_active, publishing_active,
                                   cover_rehosting_permitted, notes)
            VALUES (@name, @url, @countries, TRUE, TRUE, TRUE, @notes)
            RETURNING id
            """;

        await using var cmd = new NpgsqlCommand(insert, conn);
        cmd.Parameters.AddWithValue("name", MerchantName);
        cmd.Parameters.AddWithValue("url", "https://www.dubraybooks.ie");
        cmd.Parameters.AddWithValue("countries", new[] { "IE" });
        cmd.Parameters.AddWithValue("notes",
            "Local development seed. Catalogue data read from the public website, not from a " +
            "merchant feed. Prices are a point-in-time snapshot and must not be published.");

        return (int)(await cmd.ExecuteScalarAsync(ct))!;
    }

    private static async Task<int> UpsertCoreProductAsync(NpgsqlConnection conn, Book book, CancellationToken ct)
    {
        const string select = "SELECT id FROM core_products WHERE barcode = @barcode";
        await using (var find = new NpgsqlCommand(select, conn))
        {
            find.Parameters.AddWithValue("barcode", book.Isbn);
            if (await find.ExecuteScalarAsync(ct) is int existing)
                return existing;
        }

        const string insert = """
            INSERT INTO core_products (name, barcode, brand, category, product_type, is_active)
            VALUES (@name, @barcode, '', '', @type, TRUE)
            RETURNING id
            """;

        await using var cmd = new NpgsqlCommand(insert, conn);
        cmd.Parameters.AddWithValue("name", book.Title);
        cmd.Parameters.AddWithValue("barcode", book.Isbn);
        cmd.Parameters.AddWithValue("type", "Fiction");

        return (int)(await cmd.ExecuteScalarAsync(ct))!;
    }

    private static async Task UpsertMerchantProductAsync(
        NpgsqlConnection conn, int merchantId, int coreProductId, Book book, CancellationToken ct)
    {
        // correlation_status 1 = AutoCorrelated. Correlation itself is not run here; the rows
        // arrive already pointing at their core product so the downstream stages have input.
        const string sql = """
            INSERT INTO merchant_products
                (merchant_id, external_id, title, availability, price, currency,
                 link, image_link, gtin, condition, product_type,
                 correlation_status, core_product_id, correlated_at, is_active)
            VALUES
                (@merchantId, @externalId, @title, @availability, @price, 'EUR',
                 @link, @imageLink, @gtin, 'new', 'Fiction',
                 1, @coreProductId, NOW(), TRUE)
            ON CONFLICT (merchant_id, external_id) DO UPDATE SET
                title            = EXCLUDED.title,
                availability     = EXCLUDED.availability,
                price            = EXCLUDED.price,
                image_link       = EXCLUDED.image_link,
                core_product_id  = EXCLUDED.core_product_id,
                last_seen_at     = NOW()
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("merchantId", merchantId);
        cmd.Parameters.AddWithValue("externalId", book.Isbn);
        cmd.Parameters.AddWithValue("title", book.Title);
        cmd.Parameters.AddWithValue("availability", book.Availability);
        cmd.Parameters.AddWithValue("price", book.Price);
        cmd.Parameters.AddWithValue("link", $"https://www.dubraybooks.ie/product/{book.Isbn}");
        cmd.Parameters.AddWithValue("imageLink", (object?)book.ImageLink ?? DBNull.Value);
        cmd.Parameters.AddWithValue("gtin", book.Isbn);
        cmd.Parameters.AddWithValue("coreProductId", coreProductId);

        await cmd.ExecuteNonQueryAsync(ct);
    }
}
