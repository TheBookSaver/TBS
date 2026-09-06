using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using TBS.DataAccess.PostgreSQL;
using TBS.DataModel;
using TBS.DataModel.Models.Merchant;
using TBS.FeedEngine.Abstractions;

namespace TBS.FeedEngine.Sources;

/// <summary>
/// Downloads a merchant's active feed over HTTP(S). The feed URL comes from
/// MerchantFeed.OriginalUrl (via IMerchantFeedRepository), not from configuration, so it can be
/// managed per-merchant through the TBS.Admin UI rather than requiring a redeploy.
/// </summary>
public class HttpFeedSource(HttpClient httpClient, IMerchantFeedRepository merchantFeedRepository) : IFeedSource
{
    public string SourceType => "HTTP";

    public async Task<Result<Stream>> FetchAsync(int merchantId, CancellationToken ct = default)
    {
        var feeds = await merchantFeedRepository.GetByMerchantIdAsync(merchantId, ct);
        var feed = feeds.FirstOrDefault(f => f.IsActive);
        if (feed is null)
            return Result<Stream>.Fail($"Merchant {merchantId} has no active feed configured.");

        return await FetchOnceAsync(feed.OriginalUrl, feed, ct);
    }

    /// <summary>
    /// Fetches a single page of a feed. When <paramref name="pageNumber"/> is null, or the feed has
    /// no <see cref="MerchantFeed.PagingParamName"/> configured, the feed's original URL is fetched
    /// unmodified. Otherwise the configured paging parameter is added/overwritten with
    /// <paramref name="pageNumber"/>.
    /// </summary>
    /// <remarks>
    /// This method intentionally does NOT decide when paging should stop - it has no visibility
    /// into the feed's format (XML/CSV/JSON) or content, so it can't tell an empty result page from
    /// a "no more pages" page written differently per merchant (e.g. an RSS wrapper with zero
    /// &lt;item&gt; elements but a non-empty body). That decision belongs to the caller (the
    /// provider), which parses the page and knows whether it yielded zero items.
    /// </remarks>
    public async Task<Result<Stream>> FetchPageAsync(MerchantFeed feed, int? pageNumber, CancellationToken ct = default)
    {
        // Rebuild the URL from BaseUrl + SettingsJson so that any parameter changed in
        // TBS.Admin (e.g. limit=1000) takes effect without editing the OriginalUrl field.
        var settings = feed.GetSettings();

        if (pageNumber is not null && !string.IsNullOrWhiteSpace(feed.PagingParamName))
            settings[feed.PagingParamName!] = pageNumber.Value.ToString();

        var url = settings.Count > 0
            ? TBS.Common.Http.UrlBuilder.Build(feed.BaseUrl, settings)
            : feed.BaseUrl;

        return await FetchOnceAsync(url, feed, ct);
    }

    private async Task<Result<Stream>> FetchOnceAsync(string url, MerchantFeed feed, CancellationToken ct)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return Result<Stream>.Fail($"Feed {feed.Id} has an invalid URL: '{url}'.");

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var response = await httpClient.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct);

                if (!response.IsSuccessStatusCode)
                {
                    // Rate-limited or momentarily unavailable: back off and retry a few times
                    // rather than failing the whole page (and, for paged feeds, aborting every
                    // remaining page) on a transient blip.
                    var isRetryable = response.StatusCode == System.Net.HttpStatusCode.TooManyRequests
                        || response.StatusCode == System.Net.HttpStatusCode.InternalServerError
                        || response.StatusCode == System.Net.HttpStatusCode.ServiceUnavailable;

                    if (isRetryable && attempt < feed.MaxRetries)
                    {
                        var delay = GetRetryDelay(response, attempt, feed.ErrorCooldownMs);
                        await Task.Delay(delay, ct);
                        continue;
                    }

                    return Result<Stream>.Fail(
                        $"Feed request to '{uri}' failed with status {(int)response.StatusCode} {response.ReasonPhrase}.");
                }

                // Buffer into memory so the returned stream stays readable after this method (and
                // the underlying HttpResponseMessage) goes out of scope. Feeds are expected to be
                // moderately sized product catalogs, not multi-gigabyte payloads.
                var buffer = new MemoryStream();
                await response.Content.CopyToAsync(buffer, ct);
                buffer.Position = 0;
                return Result<Stream>.Ok(buffer);
            }
            catch (Exception ex)
            {
                return Result<Stream>.Fail($"Failed to fetch feed {feed.Id} from '{url}': {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Determines how long to wait before retrying a rate-limited/unavailable response. Honors
    /// the server's Retry-After header (either as a delta-seconds or an HTTP-date value) when
    /// present; otherwise falls back to an exponential backoff based on the feed's configured
    /// <see cref="MerchantFeed.ErrorCooldownMs"/> and the retry attempt number.
    /// </summary>
    private static TimeSpan GetRetryDelay(HttpResponseMessage response, int attempt, int errorCooldownMs)
    {
        var retryAfter = response.Headers.RetryAfter;
        if (retryAfter is not null)
        {
            if (retryAfter.Delta is { } delta)
                return delta;

            if (retryAfter.Date is { } date)
            {
                var untilDate = date - DateTimeOffset.UtcNow;
                if (untilDate > TimeSpan.Zero)
                    return untilDate;
            }
        }

        return TimeSpan.FromMilliseconds(errorCooldownMs * Math.Pow(2, attempt));
    }

    /// <summary>
    /// Adds (or overwrites, if already present) a single query-string parameter on a URL while
    /// preserving all other existing query parameters.
    /// </summary>
    private static string AppendOrReplaceQueryParam(string url, string paramName, string value)
    {
        var uri = new Uri(url, UriKind.Absolute);
        var baseUrl = uri.GetLeftPart(UriPartial.Path);

        var query = new Dictionary<string, string>();
        foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var idx = pair.IndexOf('=');
            var key = idx >= 0 ? pair[..idx] : pair;
            var val = idx >= 0 ? pair[(idx + 1)..] : string.Empty;
            query[Uri.UnescapeDataString(key)] = Uri.UnescapeDataString(val);
        }

        query[paramName] = value;

        var newQuery = string.Join('&', query.Select(kv =>
            $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value)}"));

        return newQuery.Length > 0 ? $"{baseUrl}?{newQuery}" : baseUrl;
    }
}
