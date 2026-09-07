using System.Security.Cryptography;
using System.Text;

namespace TBS.Services.CoreApi.Middleware;

/// <summary>
/// API key authentication for internal clients (TBS.Admin, TBS.Monitor).
///
/// JWT upgrade path: replace this middleware with
/// AddAuthentication().AddJwtBearer() without changing any controllers.
/// </summary>
public class ApiKeyMiddleware(RequestDelegate next, IConfiguration config)
{
    private const string ApiKeyHeader = "X-Api-Key";

    public async Task InvokeAsync(HttpContext context)
    {
        // Operational endpoints are unauthenticated: an orchestrator probing
        // liveness has no credentials, and a scrape target that 401s looks
        // identical to one that is down.
        if (context.Request.Path.StartsWithSegments("/health") ||
            context.Request.Path.StartsWithSegments("/metrics"))
        {
            await next(context);
            return;
        }

        if (!context.Request.Headers.TryGetValue(ApiKeyHeader, out var providedKey) ||
            !IsValidKey(providedKey.ToString()))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsync("Unauthorized");
            return;
        }

        await next(context);
    }

    /// <summary>
    /// Compares in constant time.
    ///
    /// The legacy implementation used <c>providedKey != config["ApiKey"]</c>.
    /// String equality short-circuits on the first differing byte, so response
    /// time leaks how many leading characters were correct and the key can be
    /// recovered a character at a time rather than by brute force. See
    /// docs/audit-findings.md section 3.1.
    ///
    /// FixedTimeEquals requires equal-length inputs to be meaningful, so the
    /// length check is done first and deliberately: key length is not a secret,
    /// and comparing a padded buffer would just move the leak.
    /// </summary>
    private bool IsValidKey(string providedKey)
    {
        var expected = config["ApiKey"];

        if (string.IsNullOrEmpty(expected) || string.IsNullOrEmpty(providedKey))
        {
            return false;
        }

        var providedBytes = Encoding.UTF8.GetBytes(providedKey);
        var expectedBytes = Encoding.UTF8.GetBytes(expected);

        if (providedBytes.Length != expectedBytes.Length)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes);
    }
}