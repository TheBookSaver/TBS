using TBS.DataAccess.ClickHouse;
using TBS.DataAccess.Elastic;
using TBS.DataAccess.PostgreSQL;
using TBS.ServiceDefaults;
using TBS.ServiceDefaults.HealthChecks;
using TBS.Services.ElasticSync;
using TBS.Workers;

var builder = WebApplication.CreateBuilder(args);

builder.AddTbsWorkerDefaults();

builder.Services.AddHostedService<Worker>();

// Metadata source.
builder.Services.AddSingleton<ICoreProductRepository, CoreProductRepository>();
builder.Services.AddSingleton<IWatermarkStore, ServiceWatermarkRepository>();
builder.Services.AddSingleton<WatermarkProcessor>();

// Price source: the cheapest-offer aggregate lives in ClickHouse B.
builder.Services.AddClickHouseB(builder.Configuration);

// Destination.
builder.Services.AddSingleton<ElasticClientFactory>();
builder.Services.AddSingleton<IBookIndexRepository, BookIndexRepository>();

builder.Services.AddHealthChecks()
    .AddPostgreSqlCheck(builder.Configuration)
    .AddClickHouseCheck(builder.Configuration, ClickHouseServiceCollectionExtensions.DatabaseB)
    .AddElasticsearchCheck(builder.Configuration);

var app = builder.Build();

app.MapTbsDefaultEndpoints();

await app.RunAsync();
