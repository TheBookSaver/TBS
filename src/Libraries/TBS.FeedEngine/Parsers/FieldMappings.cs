using System.Text.Json;
using System.Text.Json.Serialization;

namespace TBS.FeedEngine.Parsers;

/// <summary>
/// Deserialized shape of FeedSchema.FieldMappingsJson, shared by all format parsers.
/// "fields" keys correspond to TBS.DataModel.Models.Product.MerchantProduct property names
/// (snake_case), values are format-specific locators (XPath for xml, column name for csv,
/// JSON path for json).
/// </summary>
public class FieldMappings
{
    /// <summary>XPath (xml) or JSON path (json) locating each item/row. Unused for csv.</summary>
    [JsonPropertyName("item_path")]
    public string?                    ItemPath  { get; set; }

    /// <summary>csv only.</summary>
    [JsonPropertyName("delimiter")]
    public string?                    Delimiter { get; set; }

    /// <summary>csv only.</summary>
    [JsonPropertyName("has_header")]
    public bool                       HasHeader { get; set; } = true;

    [JsonPropertyName("fields")]
    public Dictionary<string, string> Fields    { get; set; } = new();

    public static FieldMappings Parse(string fieldMappingsJson) =>
        JsonSerializer.Deserialize<FieldMappings>(fieldMappingsJson) ?? new FieldMappings();
}
