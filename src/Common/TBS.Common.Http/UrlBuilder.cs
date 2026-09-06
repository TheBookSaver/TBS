namespace TBS.Common.Http;

/// <summary>
/// Builds a URL from a base address plus a set of query-string parameters, and parses
/// query strings back into key/value pairs. Values are URL-encoded/decoded automatically.
/// </summary>
public static class UrlBuilder
{
    /// <summary>Combines a base URL (scheme + host + path, no query string) with query parameters.</summary>
    public static string Build(string baseUrl, IReadOnlyDictionary<string, string> queryParameters)
    {
        Guard.NotNullOrWhiteSpace(baseUrl, nameof(baseUrl));

        var basePart = baseUrl.Split('?')[0];
        if (queryParameters.Count == 0)
            return basePart;

        var query = string.Join('&', queryParameters.Select(kvp =>
            $"{Uri.EscapeDataString(kvp.Key)}={Uri.EscapeDataString(kvp.Value)}"));

        return $"{basePart}?{query}";
    }

    /// <summary>Splits a full URL into its base URL (no query string) and parsed query parameters.</summary>
    public static (string BaseUrl, Dictionary<string, string> QueryParameters) Parse(string url)
    {
        Guard.NotNullOrWhiteSpace(url, nameof(url));

        var parameters = new Dictionary<string, string>();

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return (url, parameters);

        var baseUrl = uri.GetLeftPart(UriPartial.Path);
        var query = uri.Query.TrimStart('?');

        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separatorIndex = pair.IndexOf('=');
            var key = separatorIndex >= 0 ? pair[..separatorIndex] : pair;
            var value = separatorIndex >= 0 ? pair[(separatorIndex + 1)..] : string.Empty;
            parameters[Uri.UnescapeDataString(key)] = Uri.UnescapeDataString(value);
        }

        return (baseUrl, parameters);
    }
}
