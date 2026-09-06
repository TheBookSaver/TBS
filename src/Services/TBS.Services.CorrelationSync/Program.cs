using TBS.DataAccess.ClickHouse;
using TBS.DataAccess.PostgreSQL;
using TBS.ServiceDefaults;
using TBS.ServiceDefaults.HealthChecks;
using TBS.ServiceDefaults.Options;
using TBS.Services.CorrelationSync;
using TBS.Workers;

var builder = WebApplication.CreateBuilder(args);

builder.AddTbsWorkerDefaults();
builder.Services.AddValidatedOptions<KafkaOptions>(builder.Configuration, KafkaOptions.SectionName);

builder.Services.AddHostedService<Worker>();

// Destination: the correlation mapping in ClickHouse A.
builder.Services.AddClickHouseA(builder.Configuration);

// Source of truth for the catch-up scan.
builder.Services.AddSingleton<IMerchantProductListingRepository, MerchantProductListingRepository>();
builder.Services.AddSingleton<IWatermarkStore, ServiceWatermarkRepository>();

builder.Services.AddHealthChecks()
    .AddPostgreSqlCheck(builder.Configuration)
    .AddClickHouseCheck(builder.Configuration, ClickHouseServiceCollectionExtensions.DatabaseA);

var app = builder.Build();

app.MapTbsDefaultEndpoints();

await app.RunAsync();
