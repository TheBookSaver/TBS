using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Models;
using TBS.ServiceDefaults;
using TBS.ServiceDefaults.HealthChecks;
using TBS.ServiceDefaults.Options;
using TBS.Services.Correlation;

var builder = WebApplication.CreateBuilder(args);

builder.AddTbsWorkerDefaults();
builder.Services.AddValidatedOptions<KafkaOptions>(builder.Configuration, KafkaOptions.SectionName);

builder.Services.AddHostedService<Worker>();

builder.Services.AddSingleton<IMerchantProductListingRepository, MerchantProductListingRepository>();
builder.Services.AddSingleton<ICoreProductRepository, CoreProductRepository>();
builder.Services.AddSingleton<ICorrelationAlgorithmRepository, CorrelationAlgorithmRepository>();
builder.Services.AddSingleton<ICorrelationSettingsRepository, CorrelationSettingsRepository>();
builder.Services.AddSingleton<ICorrelationSettingsResolver, CorrelationSettingsResolver>();

// Registered as a collection: the worker runs whichever are enabled, in the
// execution order stored in correlation_algorithms, so adding an algorithm is a
// registration plus a database row rather than a code change at the call site.
builder.Services.AddSingleton<ICorrelationAlgorithm, BarcodeExactAlgorithm>();
builder.Services.AddSingleton<ICorrelationAlgorithm, FuzzyMatchAlgorithm>();

builder.Services.AddHealthChecks()
    .AddPostgreSqlCheck(builder.Configuration);

var app = builder.Build();

app.MapTbsDefaultEndpoints();

await app.RunAsync();
