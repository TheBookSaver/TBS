using TBS.DataAccess.ClickHouse;
using TBS.DataAccess.Elastic;
using TBS.DataAccess.PostgreSQL;
using TBS.Web.Api.Services;
using TBS.Web.DataAccess;
using TBS.Web.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddTbsWebDataAccess();
builder.Services.AddTbsWebIdentity(builder.Configuration);

// Elasticsearch. The factory holds a single configured client; the client is
// thread-safe and pools connections internally, so a singleton is correct and
// creating one per request would be actively harmful.
builder.Services.AddSingleton<ElasticClientFactory>();
builder.Services.AddScoped<IBookSearchRepository, BookSearchRepository>();

// ClickHouse, for live offers on the product page.
//
// Explicitly ClickHouse B: price_entries and click_events live in thebooksaver_rt.
// The factory defaults to ClickHouseA, which holds the raw merchant catalogue
// and has no price history — taking the default would fail at the first
// product page rather than at startup.
builder.Services.AddSingleton(sp => new ClickHouseConnectionFactory(
    sp.GetRequiredService<IConfiguration>(), "ClickHouseB"));
builder.Services.AddScoped<IProductOfferRepository, ProductOfferRepository>();

// Operational catalogue, read-only: merchant names, logos and shipping regions.
builder.Services.AddScoped<IMerchantRepository, MerchantRepository>();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<MerchantDirectory>();

// Affiliate click tracking. The queue is a singleton so the controller and the
// background writer share one channel; the writer resolves scoped repositories
// per item rather than capturing them from a request scope that has ended.
builder.Services.AddScoped<IClickEventRepository, ClickEventRepository>();
builder.Services.AddSingleton<ClickTrackingQueue>();
builder.Services.AddHostedService<ClickTrackingWriter>();
builder.Services.AddSingleton<IpHasher>();
builder.Services.AddScoped<ConsentService>();

// Region and display currency.
builder.Services.AddSingleton<RegionService>();
builder.Services.AddScoped<FxRateService>();

// ECB reference rates via Frankfurter. A short timeout because this runs on a
// background timer and must never hold a worker: stale rates are handled, a
// hung request is not.
builder.Services.AddHttpClient(FxRefreshService.HttpClientName, client =>
{
    client.BaseAddress = new Uri(
        builder.Configuration["Fx:BaseUrl"] ?? "https://api.frankfurter.dev/");
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddHostedService<FxRefreshService>();

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        // Serialise enums by name, not by ordinal.
        //
        // SearchSort values appear in indexed, bookmarkable URLs
        // (?sort=PriceAsc). Numeric serialisation would mean the response said
        // `"sort": 2` while the URL said `PriceAsc`, and renumbering the enum
        // would silently change the meaning of links already in the wild.
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

// Serves the OpenAPI document at /openapi/v1.json. This is the source the
// frontend's TypeScript types are generated from, so the API contract cannot
// drift from the client without the build noticing.
builder.Services.AddOpenApi(options =>
{
    options.AddSchemaTransformer((schema, _, _) =>
    {
        // .NET emits decimal and int as type: ["number","string"], because
        // System.Text.Json will also accept a quoted number. Technically
        // accurate, but it generates `number | string` for every numeric field
        // in the TypeScript client, which makes arithmetic and formatting fail
        // to compile at every call site.
        //
        // The API only ever *writes* real JSON numbers, so the string
        // alternative is narrowed away. The Null flag is preserved, or every
        // optional numeric field would become required.
        if (schema.Type is { } type
            && type.HasFlag(JsonSchemaType.String)
            && (type.HasFlag(JsonSchemaType.Number) || type.HasFlag(JsonSchemaType.Integer)))
        {
            schema.Type = type & ~JsonSchemaType.String;
            schema.Pattern = null;
        }

        return Task.CompletedTask;
    });
});

var app = builder.Build();

// Create/upgrade the identity schema before serving traffic.
//
// Owned here rather than by TBS.Web.Migrations because that project cannot
// reference TBS.Web.Identity without dragging Npgsql 10.x into a solution pinned
// to 9.0.3. The web.* migrator waits for identity.users to appear, so the
// ordering still holds.
//
// Safe with multiple replicas: EF takes an advisory lock, so concurrent
// starters queue rather than racing.
//
// Switchable because migrate-on-start is not always wanted: generating the
// OpenAPI document, running smoke tests, or deploying where a separate
// migration job owns the schema all need the app to start without a writable
// database. Defaults to true so the container path needs no configuration.
if (builder.Configuration.GetValue("Database:MigrateOnStartup", true))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<TbsIdentityDbContext>();
    await db.Database.MigrateAsync();
}

// Development only: the document describes the whole public surface and there
// is no reason to publish it from the production origin.
if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Liveness probe. Deliberately dependency-free so it reports whether the
// process is up, not whether downstream stores are reachable. Readiness
// checks covering Elasticsearch, ClickHouse and PostgreSQL are added later.
app.MapGet("/health/live", () => Results.Ok(new { status = "ok" }));

app.Run();
