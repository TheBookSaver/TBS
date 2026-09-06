namespace TBS.Common.Http;

/// <summary>Convenience extensions for making simple HTTP GET calls with an explicit timeout.</summary>
public static class HttpClientExtensions
{
    public static async Task<string> GetStringWithTimeoutAsync(
        this HttpClient client, Uri uri, TimeSpan timeout, CancellationToken ct = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);

        using var response = await client.GetAsync(uri, cts.Token);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(cts.Token);
    }
}
