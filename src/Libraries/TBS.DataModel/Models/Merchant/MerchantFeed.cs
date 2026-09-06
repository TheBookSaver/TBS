using System;
using System.Collections.Generic;
using System.Text.Json;

namespace TBS.DataModel.Models.Merchant;

public class MerchantFeed
{
    public int      Id           { get; set; }
    public int      MerchantId   { get; set; }
    public string?  Name         { get; set; }

    /// <summary>URL path without the query string (scheme + host + path).</summary>
    public string   BaseUrl      { get; set; } = string.Empty;

    /// <summary>The full URL exactly as originally pasted, kept for reference/audit.</summary>
    public string   OriginalUrl  { get; set; } = string.Empty;

    /// <summary>Feed format, e.g. xml/csv/json.</summary>
    public string?  Format       { get; set; }

    /// <summary>
    /// Provider key used by FeedEngineRegistry to select the parsing/ingestion logic for this
    /// specific feed (e.g. Amazon, GoogleShopping, GenericCsv). Previously this lived on
    /// Merchant, but that made it impossible for a merchant with multiple feeds to use different
    /// providers per feed, and forced every feed of a merchant to be interpreted the same way.
    /// </summary>
    public string   ProviderType { get; set; } = "GenericCsv";

    /// <summary>References the reusable <see cref="FeedSchema"/> used to parse this feed.</summary>
    public int?     SchemaId     { get; set; }

    public bool     IsActive     { get; set; } = true;

    /// <summary>Query-string parameters (and any operator-added extras) as a JSON object string.</summary>
    public string   SettingsJson { get; set; } = "{}";

    /// <summary>
    /// Name of the query-string parameter used for pagination (e.g. "page", "pageNumber", "offset").
    /// Null/empty means this feed is not paged and is fetched with a single request.
    /// </summary>
    public string?  PagingParamName  { get; set; }

    /// <summary>
    /// The value the paging parameter starts at for the first page. Varies by API - some are
    /// 1-based, some 0-based, or use an offset. Only meaningful when <see cref="PagingParamName"/>
    /// is set.
    /// </summary>
    public int?     PagingStartValue { get; set; }

    /// <summary>
    /// Delay (in milliseconds) to wait between consecutive page requests during normal sequential
    /// paging, to avoid tripping a merchant's rate limiter. Only relevant when
    /// <see cref="PagingParamName"/> is set.
    /// </summary>
    public int      PageDelayMs      { get; set; } = 300;

    /// <summary>
    /// Delay (in milliseconds) to wait before retrying after a rate-limit/transient-error response
    /// (HTTP 429, 500, or 503) from this feed, before giving up on that page. Doubles on each
    /// subsequent retry attempt (e.g. 2000ms, 4000ms, 8000ms), unless the server's Retry-After
    /// header specifies an explicit wait time, which takes priority.
    /// </summary>
    public int      ErrorCooldownMs  { get; set; } = 2000;

    /// <summary>
    /// Maximum number of retries for a single page request that comes back as a rate-limit/
    /// transient-error response (HTTP 429, 500, or 503), before giving up on that page entirely.
    /// </summary>
    public int      MaxRetries       { get; set; } = 3;

    /// <summary>
    /// Safety cap on the number of pages fetched for this feed, in case it never signals
    /// "no more pages" (e.g. it always returns at least one item due to a merchant-side bug or an
    /// unexpected paging parameter behavior). Prevents a misconfigured feed from looping
    /// indefinitely during ingestion.
    /// </summary>
    public int      MaxPages         { get; set; } = 500;

    public DateTime CreatedAt    { get; set; }
    public DateTime UpdatedAt    { get; set; }

    public Dictionary<string, string> GetSettings() =>
        string.IsNullOrWhiteSpace(SettingsJson)
            ? new Dictionary<string, string>()
            : JsonSerializer.Deserialize<Dictionary<string, string>>(SettingsJson) ?? new Dictionary<string, string>();

    public void SetSettings(Dictionary<string, string> settings) =>
        SettingsJson = JsonSerializer.Serialize(settings);
}
