using System.Net;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;

namespace TBS.ServiceDefaults.HealthChecks;

/// <summary>
/// Health check that issues a GET against a dependency's own liveness endpoint
/// and reports Unhealthy on any non-success response or transport failure.
///
/// Used for ClickHouse (<c>/ping</c>) and Elasticsearch (<c>/</c>), neither of
/// which has a first-party health check package pinned in this solution.
///
/// This exists because the legacy services registered
/// <c>builder.Services.AddHealthChecks()</c> with no checks at all and then
/// mapped <c>/health</c>, so the endpoint returned 200 even when the datastore
/// was unreachable. An orchestrator reading that endpoint was being actively
/// misled, which is worse than having no probe.
/// </summary>
public sealed class HttpEndpointHealthCheck(
    IHttpClientFactory httpClientFactory,
    ILogger<HttpEndpointHealthCheck> logger,
    string httpClientName,
    Uri endpoint,
    string dependencyName) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var client = httpClientFactory.CreateClient(httpClientName);

            using var response = await client.GetAsync(endpoint, cancellationToken)
                                             .ConfigureAwait(false);

            if (response.StatusCode is HttpStatusCode.OK)
            {
                return HealthCheckResult.Healthy($"{dependencyName} responded OK.");
            }

            return HealthCheckResult.Unhealthy(
                $"{dependencyName} returned {(int)response.StatusCode} {response.StatusCode}.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Shutdown, not a dependency failure. Rethrow so the health check
            // infrastructure treats it as cancellation rather than a red probe.
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            // TaskCanceledException without our token signalled means the
            // request timed out, which is a genuine unhealthy signal.
            logger.LogDebug(ex, "Health check for {Dependency} failed.", dependencyName);

            return HealthCheckResult.Unhealthy($"{dependencyName} is unreachable: {ex.Message}", ex);
        }
    }
}
