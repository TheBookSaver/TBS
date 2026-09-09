using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Xml.Linq;
using System.Xml.XPath;
using TBS.DataModel;
using TBS.DataModel.Models.Merchant;
using TBS.DataModel.Models.Product;
using TBS.FeedEngine.Abstractions;

namespace TBS.FeedEngine.Parsers;

/// <summary>
/// Generic RSS2/XML feed parser driven by FeedSchema.FieldMappingsJson (see FieldMappings).
/// Field locators are plain XPath expressions evaluated relative to each item element, e.g.
/// "g:price" or "title". The well-known Google Merchant Center "g:" namespace prefix is
/// registered automatically so schemas can reference it without declaring it explicitly.
/// </summary>
public class XmlFeedParser : IFeedParser
{
    private const string GoogleNamespaceUri = "http://base.google.com/ns/1.0";

    public string SupportedFormat => "XML";

    public async IAsyncEnumerable<Result<MerchantProduct>> ParseAsync(
        Stream source, int merchantId, FeedSchema schema,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        var mappings = FieldMappings.Parse(schema.FieldMappingsJson);

        XDocument? doc = null;
        string? loadError = null;
        try
        {
            doc = await XDocument.LoadAsync(source, LoadOptions.None, ct);
        }
        catch (Exception ex)
        {
            // yield return is not allowed inside a catch clause, so capture the error and
            // yield after the try/catch completes instead.
            loadError = $"Failed to load XML feed: {ex.Message}";
        }

        if (loadError is not null)
        {
            yield return Result<MerchantProduct>.Fail(loadError);
            yield break;
        }

        var nsManager = new System.Xml.XmlNamespaceManager(new System.Xml.NameTable());
        nsManager.AddNamespace("g", GoogleNamespaceUri);

        var itemPath = string.IsNullOrWhiteSpace(mappings.ItemPath) ? "//item" : mappings.ItemPath;

        List<XElement>? items = null;
        string? itemPathError = null;
        try
        {
            items = doc!.XPathSelectElements(itemPath, nsManager).ToList();
        }
        catch (Exception ex)
        {
            itemPathError = $"Invalid item_path '{itemPath}': {ex.Message}";
        }

        if (itemPathError is not null)
        {
            yield return Result<MerchantProduct>.Fail(itemPathError);
            yield break;
        }

        foreach (var item in items!)
        {
            ct.ThrowIfCancellationRequested();

            Result<MerchantProduct> result;
            try
            {
                result = Result<MerchantProduct>.Ok(BuildProduct(item, mappings, nsManager, merchantId));
            }
            catch (Exception ex)
            {
                result = Result<MerchantProduct>.Fail($"Failed to parse item: {ex.Message}");
            }

            yield return result;
        }
    }

    private static MerchantProduct BuildProduct(
        XElement item, FieldMappings mappings, System.Xml.XmlNamespaceManager nsManager, int merchantId)
    {
        string? Get(string key) =>
            mappings.Fields.TryGetValue(key, out var path)
                ? item.XPathSelectElement(path, nsManager)?.Value?.Trim()
                : null;

        var (price, currency) = ParsePriceAndCurrency(Get("price"));
        var salePrice = ParseOptionalPrice(Get("sale_price"));

        return new MerchantProduct
        {
            MerchantId            = merchantId,
            ExternalId            = Get("external_id") ?? string.Empty,
            Title                 = Get("title") ?? string.Empty,
            Description           = Get("description"),
            Link                  = Get("link"),
            ImageLink             = Get("image_link"),
            Availability          = Get("availability"),
            Price                 = price,
            Currency              = currency ?? "GBP",
            SalePrice             = salePrice,
            Gtin                  = Get("gtin"),
            Mpn                   = Get("mpn"),
            Brand                 = Get("brand"),
            Condition             = Get("condition"),
            IsAdult               = ParseYesNo(Get("adult")),
            GoogleProductCategory = Get("google_product_category"),
            ProductType           = Get("product_type"),
            ItemGroupId           = Get("item_group_id"),
            ProductDetailJson     = BuildProductDetailJson(item),
            IngestedAt            = DateTime.UtcNow,
        };
    }

    /// <summary>Splits a Google-style price string ("19.99 USD") into decimal + currency code.</summary>
    private static (decimal Price, string? Currency) ParsePriceAndCurrency(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return (0m, null);

        var parts = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var amount = decimal.TryParse(parts[0], NumberStyles.Number, CultureInfo.InvariantCulture, out var value) ? value : 0m;
        var currency = parts.Length > 1 ? parts[1] : null;
        return (amount, currency);
    }

    /// <summary>
    /// Parses an optional price, preserving the difference between "absent" and
    /// "zero".
    ///
    /// Sale price used to be read through <see cref="ParsePriceAndCurrency"/>,
    /// whose missing-value answer is 0m. Assigning that to the nullable
    /// MerchantProduct.SalePrice gave every undiscounted book a sale price of
    /// zero, which is not merely untidy: a 0.00 offer undercuts every genuine
    /// price it is compared against, and reads as free on a product page.
    /// </summary>
    private static decimal? ParseOptionalPrice(string? raw) =>
        string.IsNullOrWhiteSpace(raw) ? null : ParsePriceAndCurrency(raw).Price;

    private static bool? ParseYesNo(string? raw) => raw?.Trim().ToLowerInvariant() switch
    {
        "yes" => true,
        "no" => false,
        _ => null,
    };

    /// <summary>
    /// Captures any repeated g:product_detail (section_name/attribute_name/attribute_value) child
    /// elements as a FLAT JSON object keyed by attribute name (e.g. {"Author": "...",
    /// "Publisher": "..."}), preserving book-specific data (Author/Publisher/Translator/etc.) that
    /// Google's schema has no dedicated fields for. This shape (rather than an array of tuples) is
    /// deliberate: it lets the promotion pipeline merge old + new detail blobs cheaply via
    /// PostgreSQL's native jsonb "||" concatenation operator (new keys win, old keys not present in
    /// the new feed pull are preserved) instead of an expensive per-row application-level merge.
    /// If attribute_name collides across different section_name groups, the key is namespaced as
    /// "{section_name}.{attribute_name}" to avoid clobbering; otherwise the plain attribute_name is
    /// used as-is. Returns null if the item has no product_detail entries.
    /// </summary>
    private static string? BuildProductDetailJson(XElement item)
    {
        XNamespace g = GoogleNamespaceUri;
        var rawDetails = item.Elements(g + "product_detail")
            .Select(d => new
            {
                SectionName   = d.Element(g + "section_name")?.Value,
                AttributeName  = d.Element(g + "attribute_name")?.Value,
                AttributeValue = d.Element(g + "attribute_value")?.Value,
            })
            .Where(d => !string.IsNullOrWhiteSpace(d.AttributeName))
            .ToList();

        if (rawDetails.Count == 0)
            return null;

        var duplicateAttributeNames = rawDetails
            .GroupBy(d => d.AttributeName, StringComparer.OrdinalIgnoreCase)
            .Where(g2 => g2.Count() > 1)
            .Select(g2 => g2.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var flat = new Dictionary<string, string?>();
        foreach (var detail in rawDetails)
        {
            var key = duplicateAttributeNames.Contains(detail.AttributeName!) && !string.IsNullOrWhiteSpace(detail.SectionName)
                ? $"{detail.SectionName}.{detail.AttributeName}"
                : detail.AttributeName!;

            // Last one wins if the same key still collides after namespacing; acceptable for a
            // best-effort raw capture ahead of downstream contributor-extraction processing.
            flat[key] = detail.AttributeValue;
        }

        return JsonSerializer.Serialize(flat);
    }
}
