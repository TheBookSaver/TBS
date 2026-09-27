using TBS.DataAccess.PostgreSQL;
using TBS.ServiceDefaults;
using TBS.ServiceDefaults.HealthChecks;
using TBS.Services.Images;

var builder = WebApplication.CreateBuilder(args);

builder.AddTbsWorkerDefaults();

builder.Services.Configure<ImagesOptions>(
    builder.Configuration.GetSection(ImagesOptions.SectionName));

builder.Services.AddHostedService<Worker>();

// Candidate and permission source.
builder.Services.AddSingleton<ICoverCandidateRepository, CoverCandidateRepository>();

// Pipeline. The fetcher is a singleton because it holds per-merchant pacing state; it
// takes IHttpClientFactory rather than a typed HttpClient so handler lifetime stays
// managed and the singleton does not capture a transient client.
builder.Services.AddHttpClient(HttpCoverImageFetcher.HttpClientName);
builder.Services.AddSingleton<ICoverImageFetcher, HttpCoverImageFetcher>();
builder.Services.AddSingleton<ICoverTranscoder, VipsCoverTranscoder>();
builder.Services.AddSingleton<ICoverMetadataInspector, VipsCoverMetadataInspector>();
builder.Services.AddSingleton<ICoverStore, FileSystemCoverStore>();
builder.Services.AddSingleton<CoverAcquisitionService>();
builder.Services.AddSingleton<CoverTakedownReconciler>();
builder.Services.AddSingleton<CoverPlaceholderGenerator>();

builder.Services.AddHealthChecks()
    .AddPostgreSqlCheck(builder.Configuration);

var app = builder.Build();

app.MapTbsDefaultEndpoints();

await app.RunAsync();
