using Npgsql;

var cs = Environment.GetEnvironmentVariable("ConnectionStrings__PostgreSQL");
if (string.IsNullOrWhiteSpace(cs)) { Console.WriteLine("no connection string"); return; }

await using var conn = new NpgsqlConnection(cs);
await conn.OpenAsync();

async Task<object> Scalar(string sql)
{
    await using var cmd = new NpgsqlCommand(sql, conn);
    return await cmd.ExecuteScalarAsync() ?? "null";
}

Console.WriteLine($"merchants                     = {await Scalar("SELECT COUNT(*) FROM merchants")}");
Console.WriteLine($"merchants permitting rehost   = {await Scalar("SELECT COUNT(*) FROM merchants WHERE cover_rehosting_permitted")}");
Console.WriteLine($"core_products                 = {await Scalar("SELECT COUNT(*) FROM core_products")}");
Console.WriteLine($"merchant_products             = {await Scalar("SELECT COUNT(*) FROM merchant_products")}");
Console.WriteLine($"  ... correlated               = {await Scalar("SELECT COUNT(*) FROM merchant_products WHERE core_product_id IS NOT NULL")}");
Console.WriteLine($"  ... with image_link          = {await Scalar("SELECT COUNT(*) FROM merchant_products WHERE core_product_id IS NOT NULL AND btrim(COALESCE(image_link,'')) <> ''")}");
Console.WriteLine($"cover candidates              = {await Scalar("SELECT COUNT(*) FROM core_product_cover_candidates")}");
Console.WriteLine($"stored covers                 = {await Scalar("SELECT COUNT(*) FROM core_product_covers")}");
Console.WriteLine();
Console.WriteLine($"max merchant_products.id      = {await Scalar("SELECT COALESCE(MAX(id),0) FROM merchant_products")}");
Console.WriteLine($"dubray merchant_products ids  = {await Scalar("SELECT COALESCE(MIN(id),0)::text || ' .. ' || COALESCE(MAX(id),0)::text FROM merchant_products mp JOIN merchants m ON m.id = mp.merchant_id WHERE m.cover_rehosting_permitted")}");
Console.WriteLine($"dubray candidates             = {await Scalar("SELECT COUNT(*) FROM core_product_cover_candidates c JOIN merchants m ON m.id = c.merchant_id WHERE m.cover_rehosting_permitted")}");
