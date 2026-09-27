using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TBS.DataModel.Models;

namespace TBS.Services.Images;

/// <summary>
/// Downloads cover bytes, pacing requests per merchant.
///
/// ADR-0028 requires a configurable inter-request delay per merchant so the crawl does not
/// hammer, or get blocked by, merchant image servers. The pacing is deliberately per
/// merchant rather than global: crawling fifty merchants concurrently is fine and is what
/// makes ~70M images tractable, while two concurrent requests to one merchant is not.
/// </summary>
public sealed class HttpCoverImageFetcher(
    IHttpClientFactory httpClientFactory,
    IOptions<ImagesOptions> options,
    ILogger<HttpCoverImageFetcher> logger) : ICoverImageFetcher
{
    /// <summary>Named client so handler lifetime stays managed by the factory.</summary>
    public const string HttpClientName = "covers";
    private readonly ImagesOptions _options = options.Value;

    /// <summary>One gate per merchant, so pacing on a slow merchant never stalls the others.</summary>
    private readonly ConcurrentDictionary<int, SemaphoreSlim> _merchantGates = new();

    private readonly ConcurrentDictionary<int, DateTimeOffset> _lastRequestAt = new();

    public async Task<CoverFetchResult> FetchAsync(
        CoreProductCoverCandidate candidate, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(candidate);

        if (!Uri.TryCreate(candidate.SourceUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return CoverFetchResult.Failure($"Source URL is not an absolute http(s) URI: '{candidate.SourceUrl}'.");
        }

        var gate = _merchantGates.GetOrAdd(candidate.MerchantId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await ApplyPolitenessDelayAsync(candidate.MerchantId, ct).ConfigureAwait(false);
            return await DownloadAsync(uri, candidate, ct).ConfigureAwait(false);
        }
        finally
        {
            _lastRequestAt[candidate.MerchantId] = DateTimeOffset.UtcNow;
            gate.Release();
        }
    }

    private async Task ApplyPolitenessDelayAsync(int merchantId, CancellationToken ct)
    {
        var delay = _options.MerchantRequestDelays.TryGetValue(merchantId, out var configured)
            ? configured
            : _options.DefaultMerchantRequestDelay;

        if (delay <= TimeSpan.Zero || !_lastRequestAt.TryGetValue(merchantId, out var last))
            return;

        // Measure from the previous request so slow responses count towards the delay
        // rather than being added to it - otherwise the effective rate silently halves.
        var elapsed = DateTimeOffset.UtcNow - last;
        if (elapsed < delay)
            await Task.Delay(delay - elapsed, ct).ConfigureAwait(false);
    }

    private async Task<CoverFetchResult> DownloadAsync(
        Uri uri, CoreProductCoverCandidate candidate, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(_options.FetchTimeout);

        try
        {
            var httpClient = httpClientFactory.CreateClient(HttpClientName);

            using var response = await httpClient
                .GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
                return CoverFetchResult.Failure($"HTTP {(int)response.StatusCode} from {uri.Host}.");

            // Trust the declared length only as an early reject; it may be absent or lie,
            // so the read below is bounded independently.
            if (response.Content.Headers.ContentLength is { } declared && declared > _options.MaxSourceBytes)
                return CoverFetchResult.Failure($"Declared size {declared} exceeds cap {_options.MaxSourceBytes}.");

            var content = await ReadBoundedAsync(response, timeout.Token).ConfigureAwait(false);
            if (content is null)
                return CoverFetchResult.Failure($"Response body exceeded cap {_options.MaxSourceBytes}.");

            if (content.Length == 0)
                return CoverFetchResult.Failure("Response body was empty.");

            return CoverFetchResult.Success(content, response.Content.Headers.ContentType?.MediaType);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return CoverFetchResult.Failure($"Timed out after {_options.FetchTimeout}.");
        }
        catch (HttpRequestException ex)
        {
            logger.LogDebug(ex, "Cover fetch failed for candidate {CandidateId}", candidate.Id);
            return CoverFetchResult.Failure(ex.Message);
        }
    }

    /// <summary>Reads the body, returning null if it exceeds the cap. Never buffers past the cap.</summary>
    private async Task<byte[]?> ReadBoundedAsync(HttpResponseMessage response, CancellationToken ct)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var buffer = new MemoryStream();

        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > _options.MaxSourceBytes)
                return null;

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }
}
