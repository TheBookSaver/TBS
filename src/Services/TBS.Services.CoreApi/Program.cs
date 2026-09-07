using TBS.DataAccess.ClickHouse;
using TBS.DataAccess.PostgreSQL;
using TBS.ServiceDefaults;
using TBS.ServiceDefaults.HealthChecks;
using TBS.Services.CoreApi.Middleware;

var builder = WebApplication.CreateBuilder(args);

// httpInstrumentation: true, unlike the workers. This is a request-serving
// API, so ASP.NET Core request metrics are signal rather than noise.
builder.AddTbsServiceDefaults(httpInstrumentation: true);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

builder.Services.AddSingleton<IMerchantRepository, MerchantRepository>();
builder.Services.AddSingleton<IMerchantFeedRepository, MerchantFeedRepository>();
builder.Services.AddSingleton<IMerchantProductListingRepository, MerchantProductListingRepository>();
builder.Services.AddSingleton<ICoreProductRepository, CoreProductRepository>();

builder.Services.AddClickHouseA(builder.Configuration);

builder.Services.AddHealthChecks()
    .AddPostgreSqlCheck(builder.Configuration)
    .AddClickHouseCheck(builder.Configuration, ClickHouseServiceCollectionExtensions.DatabaseA);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Registered before MapControllers so every controller route is covered.
// The middleware exempts /health and /metrics itself, because an
// orchestrator probing liveness has no credentials and a scrape target
// that returns 401 looks identical to one that is down.
app.UseMiddleware<ApiKeyMiddleware>();

app.MapControllers();
app.MapTbsDefaultEndpoints();

await app.RunAsync();