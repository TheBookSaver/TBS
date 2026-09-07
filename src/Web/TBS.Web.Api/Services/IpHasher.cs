using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace TBS.Web.Api.Services;

/// <summary>
/// Produces the pseudonymous address hash stored with affiliate clicks.
///
/// Three differences from a plain salted SHA-256:
///
///   1. HMAC rather than hash(secret + value). HMAC is the construction
///      designed for keyed authentication; concatenation is vulnerable to
///      length-extension and is simply the wrong primitive for the job.
///   2. The key is required. A hardcoded fallback would silently produce
///      hashes anyone reading the source could reverse — and because IPv4 is
///      only 2^32 addresses, reversing an unsalted or known-salt hash is
///      seconds of GPU time, not a theoretical attack.
///   3. The key is rotated weekly by mixing in an epoch label. That caps the
///      damage if the key leaks and makes cross-week correlation of a visitor
///      impossible by construction, which is a privacy property rather than a
///      limitation.
/// </summary>
public sealed class IpHasher(IConfiguration configuration, ILogger<IpHasher> logger)
{
    public const string SecretConfigKey = "ClickTracking:IpHashSecret";

    /// <summary>
    /// Current rotation label, e.g. "2026-W07". Stored beside the hash so rows
    /// written either side of a boundary can be compared correctly rather than
    /// the epoch being inferred from a timestamp.
    /// </summary>
    public static string CurrentEpoch(DateTime? utcNow = null)
    {
        var now = utcNow ?? DateTime.UtcNow;
        var week = ISOWeek.GetWeekOfYear(now);
        var year = ISOWeek.GetYear(now);

        return string.Create(CultureInfo.InvariantCulture, $"{year}-W{week:D2}");
    }

    /// <summary>
    /// Hashes an address, or returns null when it cannot be done safely.
    ///
    /// Returning null on a missing key is deliberate: losing a fraud signal is
    /// recoverable, whereas writing a trivially reversible pseudonym is a
    /// personal-data incident that cannot be undone once the rows exist.
    /// </summary>
    public byte[]? Hash(string? ipAddress, string epoch)
    {
        if (string.IsNullOrWhiteSpace(ipAddress)) return null;

        var secret = configuration[SecretConfigKey];

        if (string.IsNullOrWhiteSpace(secret))
        {
            logger.LogError(
                "{Key} is not configured; affiliate clicks will be recorded without an address hash, "
                + "disabling click-fraud detection.", SecretConfigKey);
            return null;
        }

        var key = Encoding.UTF8.GetBytes(secret + ":" + epoch);
        return HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(ipAddress));
    }
}
