using TBS.DataAccess.ClickHouse;
using TBS.DataAccess.PostgreSQL;
using TBS.ServiceDefaults;
using TBS.ServiceDefaults.HealthChecks;
using TBS.Services.LakeProcessor;

var builder = WebApplication.CreateBuilder(args);

builder.AddTbsWorkerDefaults();

builder.Services.AddHostedService<Worker>();

// Source: raw merchant catalogue in ClickHouse A.
builder.Services.AddClickHouseA(builder.Configuration);

// Destination and rule storage: PostgreSQL.
builder.Services.AddSingleton<IMerchantRepository, MerchantRepository>();
builder.Services.AddSingleton<IMerchantFeedRepository, MerchantFeedRepository>();
builder.Services.AddSingleton<IMerchantProductListingRepository, MerchantProductListingRepository>();
builder.Services.AddSingleton<IPromotionRuleRepository, PromotionRuleRepository>();
builder.Services.AddSingleton<IPromotionRuleResolver, PromotionRuleResolver>();
builder.Services.AddSingleton<FilterPipeline>();

builder.Services.AddHealthChecks()
    .AddPostgreSqlCheck(builder.Configuration)
    .AddClickHouseCheck(builder.Configuration, ClickHouseServiceCollectionExtensions.DatabaseA);

var app = builder.Build();

app.MapTbsDefaultEndpoints();

await app.RunAsync();
