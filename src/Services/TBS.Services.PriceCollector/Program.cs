using TBS.DataAccess.ClickHouse;
using TBS.DataAccess.PostgreSQL;
using TBS.ServiceDefaults;
using TBS.ServiceDefaults.HealthChecks;
using TBS.Services.PriceCollector;
using TBS.Workers;

var builder = WebApplication.CreateBuilder(args);

// Npgsql compatibility switch, OpenTelemetry with the Prometheus exporter,
// base health checks and validated WorkerOptions. In the legacy solution every
// one of these was hand-written in each service's Program.cs.
builder.AddTbsWorkerDefaults();

builder.Services.AddHostedService<Worker>();

// ClickHouse A is the source (raw catalogue plus correlation mapping),
// ClickHouse B is the destination (price entries).
builder.Services.AddClickHouseA(builder.Configuration);
builder.Services.AddClickHouseB(builder.Configuration);

// PostgreSQL holds the durable keyset cursors.
builder.Services.AddSingleton<IWatermarkStore, ServiceWatermarkRepository>();
builder.Services.AddSingleton<WatermarkProcessor>();

// Real probes, not a bare AddHealthChecks(). The legacy service mapped /health
// with no checks registered, so it returned 200 while ClickHouse was down.
builder.Services.AddHealthChecks()
    .AddPostgreSqlCheck(builder.Configuration)
    .AddClickHouseCheck(builder.Configuration, ClickHouseServiceCollectionExtensions.DatabaseA)
    .AddClickHouseCheck(builder.Configuration, ClickHouseServiceCollectionExtensions.DatabaseB);

var app = builder.Build();

app.MapTbsDefaultEndpoints();

await app.RunAsync();
