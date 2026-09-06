using System.Data.Common;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;

namespace TBS.ServiceDefaults.HealthChecks;

/// <summary>
/// Registration helpers for real dependency probes.
///
/// Each is opt-in per service, because a service should only report unhealthy
/// for dependencies it actually needs. Registering every probe everywhere would
/// make an unrelated outage take down services that never touch that store.
/// </summary>
public static class HealthCheckRegistrationExtensions
{
    /// <summary>Tags applied to probes that gate readiness.</summary>
    public static readonly string[] ReadinessTags = ["ready"];

    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Adds a PostgreSQL probe using the named connection string.
    /// </summary>
    public static IHealthChecksBuilder AddPostgreSqlCheck(
        this IHealthChecksBuilder builder,
        IConfiguration configuration,
        string connectionStringName = "PostgreSQL",
        string? name = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString(connectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Cannot register a PostgreSQL health check: connection string " +
                $"'{connectionStringName}' is not configured.");
        }

        return builder.AddNpgSql(
            connectionString,
            name: name ?? $"postgresql:{connectionStringName}",
            tags: ReadinessTags,
            timeout: ProbeTimeout);
    }

    /// <summary>
    /// Adds a ClickHouse probe against the server's <c>/ping</c> endpoint,
    /// deriving the address from the named ADO-style connection string.
    /// </summary>
    public static IHealthChecksBuilder AddClickHouseCheck(
        this IHealthChecksBuilder builder,
        IConfiguration configuration,
        string connectionStringName,
        string? name = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString(connectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Cannot register a ClickHouse health check: connection string " +
                $"'{connectionStringName}' is not configured.");
        }

        var endpoint = BuildClickHousePingUri(connectionString, connectionStringName);
        var checkName = name ?? $"clickhouse:{connectionStringName}";

        return builder.AddHttpEndpointCheck(checkName, endpoint, checkName);
    }

    /// <summary>
    /// Adds an Elasticsearch probe against the cluster root, which returns 200
    /// with version information when the node is serving.
    /// </summary>
    public static IHealthChecksBuilder AddElasticsearchCheck(
        this IHealthChecksBuilder builder,
        IConfiguration configuration,
        string configKey = "Elasticsearch:Url",
        string name = "elasticsearch")
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configuration);

        var url = configuration[configKey];
        if (string.IsNullOrWhiteSpace(url))
        {
            throw new InvalidOperationException(
                $"Cannot register an Elasticsearch health check: '{configKey}' is not configured.");
        }

        // Uri.TryCreate with UriKind.Absolute is not sufficient on its own:
        // "elasticsearch:9200" parses successfully as scheme "elasticsearch"
        // with path "9200". The scheme has to be checked explicitly.
        //
        // This is the same trap as the click-out open redirect recorded in
        // docs/audit-findings.md section 2.6, and it is worth stating plainly:
        // an absolute URI is not the same thing as an HTTP URL.
        if (!Uri.TryCreate(url, UriKind.Absolute, out var endpoint) ||
            (endpoint.Scheme != Uri.UriSchemeHttp && endpoint.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException(
                $"Cannot register an Elasticsearch health check: '{configKey}' must be an " +
                $"absolute http or https URL (was '{url}').");
        }

        return builder.AddHttpEndpointCheck(name, endpoint, name);
    }

    private static IHealthChecksBuilder AddHttpEndpointCheck(
        this IHealthChecksBuilder builder,
        string name,
        Uri endpoint,
        string dependencyName)
    {
        builder.Services.AddHttpClient(HttpEndpointHealthCheckClientName, client =>
        {
            // Deliberately short. A probe that hangs is a probe that lies: the
            // orchestrator keeps seeing "pending" instead of "unhealthy".
            client.Timeout = ProbeTimeout;
        });

        return builder.Add(new HealthCheckRegistration(
            name,
            sp => new HttpEndpointHealthCheck(
                sp.GetRequiredService<IHttpClientFactory>(),
                sp.GetRequiredService<ILogger<HttpEndpointHealthCheck>>(),
                HttpEndpointHealthCheckClientName,
                endpoint,
                dependencyName),
            failureStatus: HealthStatus.Unhealthy,
            tags: ReadinessTags,
            timeout: ProbeTimeout));
    }

    internal const string HttpEndpointHealthCheckClientName = "tbs-healthcheck";

    /// <summary>
    /// Derives <c>http://host:port/ping</c> from a ClickHouse connection string.
    /// Uses <see cref="DbConnectionStringBuilder"/> rather than string splitting
    /// so quoting and casing are handled the same way the driver handles them.
    /// </summary>
    private static Uri BuildClickHousePingUri(string connectionString, string connectionStringName)
    {
        var parsed = new DbConnectionStringBuilder { ConnectionString = connectionString };

        var host = TryGet(parsed, "Host") ?? TryGet(parsed, "Server");
        if (string.IsNullOrWhiteSpace(host))
        {
            throw new InvalidOperationException(
                $"ClickHouse connection string '{connectionStringName}' has no Host or Server.");
        }

        // 8123 is the ClickHouse HTTP default, which is what /ping listens on.
        var port = TryGet(parsed, "Port") ?? "8123";
        if (!int.TryParse(port, out var portNumber))
        {
            throw new InvalidOperationException(
                $"ClickHouse connection string '{connectionStringName}' has a non-numeric Port '{port}'.");
        }

        var scheme = string.Equals(TryGet(parsed, "Protocol"), "https", StringComparison.OrdinalIgnoreCase)
            ? Uri.UriSchemeHttps
            : Uri.UriSchemeHttp;

        return new UriBuilder(scheme, host, portNumber, "/ping").Uri;

        static string? TryGet(DbConnectionStringBuilder b, string key) =>
            b.TryGetValue(key, out var value) ? value as string : null;
    }
}
