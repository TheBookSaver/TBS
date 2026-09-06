using TBS.DataAccess.ClickHouse;
using TBS.DataAccess.PostgreSQL;
using TBS.FeedEngine;
using TBS.FeedEngine.Abstractions;
using TBS.FeedEngine.Parsers;
using TBS.FeedEngine.Providers;
using TBS.FeedEngine.Sources;
using TBS.ServiceDefaults;
using TBS.ServiceDefaults.HealthChecks;
using TBS.Services.MerchantFeed;

var builder = WebApplication.CreateBuilder(args);

builder.AddTbsWorkerDefaults();

builder.Services.AddHostedService<Worker>();

// Destination: raw merchant catalogue in ClickHouse A.
builder.Services.AddClickHouseA(builder.Configuration);

// Merchant, feed and schema configuration lives in PostgreSQL.
builder.Services.AddSingleton<IMerchantRepository, MerchantRepository>();
builder.Services.AddSingleton<IMerchantFeedRepository, MerchantFeedRepository>();
builder.Services.AddSingleton<IFeedSchemaRepository, FeedSchemaRepository>();

// Feed engine: source, format parsers, per-ProviderType providers, and the
// registry that resolves a provider from a feed's ProviderType.
builder.Services.AddHttpClient<HttpFeedSource>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(60);
});
builder.Services.AddSingleton<XmlFeedParser>();
builder.Services.AddSingleton<CsvFeedParser>();
builder.Services.AddSingleton<JsonFeedParser>();
builder.Services.AddSingleton<IMerchantProvider, GoogleShoppingProvider>();
builder.Services.AddSingleton<IMerchantProvider, GenericCsvProvider>();
builder.Services.AddSingleton<IMerchantProvider, AmazonProvider>();
builder.Services.AddSingleton<FeedEngineRegistry>();

// The legacy service registered AddHealthChecks() with the concrete checks
// commented out, so /health returned 200 regardless of datastore state.
builder.Services.AddHealthChecks()
    .AddPostgreSqlCheck(builder.Configuration)
    .AddClickHouseCheck(builder.Configuration, ClickHouseServiceCollectionExtensions.DatabaseA);

var app = builder.Build();

app.MapTbsDefaultEndpoints();

await app.RunAsync();
