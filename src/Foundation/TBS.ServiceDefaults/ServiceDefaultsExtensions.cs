using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry.Metrics;
using TBS.ServiceDefaults.HealthChecks;
using TBS.ServiceDefaults.Options;

namespace TBS.ServiceDefaults;

/// <summary>
/// The shared startup path for every service in the solution.
///
/// In the legacy solution each of the seven services repeated the same roughly
/// 175 lines: the Npgsql timestamp switch, OpenTelemetry with runtime
/// instrumentation and the Prometheus exporter, an empty health check
/// registration, and the endpoint mapping. They had already drifted from one
/// another (one had its ClickHouse probe commented out, one added ASP.NET Core
/// instrumentation and the rest did not), which is what happens to copied
/// startup code over time.
///
/// See docs/audit-findings.md section 4.
/// </summary>
public static class ServiceDefaultsExtensions
{
    /// <summary>
    /// Applies process-wide settings, observability and the base health check
    /// registration. Call this first in Program.cs, before service-specific
    /// registrations.
    /// </summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="httpInstrumentation">
    /// Whether to collect ASP.NET Core request metrics. True for APIs; false
    /// for background workers, whose only HTTP surface is /health and /metrics
    /// and where request metrics would be noise.
    /// </param>
    public static TBuilder AddTbsServiceDefaults<TBuilder>(
        this TBuilder builder,
        bool httpInstrumentation = false)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        ConfigureNpgsqlCompatibility();

        builder.Services.AddOpenTelemetry()
            .WithMetrics(metrics =>
            {
                metrics.AddRuntimeInstrumentation()
                       .AddPrometheusExporter();

                if (httpInstrumentation)
                {
                    metrics.AddAspNetCoreInstrumentation();
                }
            });

        // Base registration only. Services opt into concrete probes via the
        // AddPostgreSqlCheck / AddClickHouseCheck / AddElasticsearchCheck
        // helpers, so a service is never gated on a store it does not use.
        builder.Services.AddHealthChecks();

        return builder;
    }

    /// <summary>
    /// Registers <see cref="WorkerOptions"/> alongside the defaults. Separate
    /// from <see cref="AddTbsServiceDefaults{TBuilder}"/> because APIs have no
    /// polling loop and should not be forced to configure one.
    /// </summary>
    public static TBuilder AddTbsWorkerDefaults<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddTbsServiceDefaults(httpInstrumentation: false);
        builder.Services.AddWorkerOptions(builder.Configuration);

        return builder;
    }

    /// <summary>
    /// Maps the standard operational endpoints.
    ///
    /// Two endpoints rather than one, because they answer different questions:
    /// <list type="bullet">
    ///   <item><c>/health</c> is liveness. The process is up. Registered probes
    ///   are excluded, so a datastore outage does not cause an orchestrator to
    ///   restart a process that is running perfectly well and would come back
    ///   into an identical outage.</item>
    ///   <item><c>/health/ready</c> is readiness. Every dependency tagged
    ///   "ready" is reachable. This is what gates traffic.</item>
    /// </list>
    /// The legacy solution mapped only <c>/health</c> and registered no probes,
    /// so it answered neither question honestly.
    /// </summary>
    public static WebApplication MapTbsDefaultEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapHealthChecks("/health", new HealthCheckOptions
        {
            Predicate = _ => false,
        });

        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains("ready"),
        });

        app.MapPrometheusScrapingEndpoint("/metrics");

        return app;
    }

    /// <summary>
    /// Makes Npgsql return <c>timestamptz</c> as UTC <see cref="DateTime"/>
    /// rather than <see cref="DateTimeOffset"/>.
    ///
    /// Carried over unchanged from the legacy services, where it was repeated
    /// verbatim in all seven. It is process-wide and must run before any
    /// NpgsqlConnection is opened, which is precisely why it belongs here
    /// rather than in seven copies of Program.cs where one could be forgotten.
    ///
    /// This is a compatibility shim, not a preference. Retiring it means
    /// auditing every DateTime mapped from a timestamptz column, so it is
    /// deliberately out of scope for the port.
    /// </summary>
    private static void ConfigureNpgsqlCompatibility() =>
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
}
