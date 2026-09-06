using System;

namespace TBS.DataModel.Models.Merchant;

/// <summary>
/// A reusable, merchant-independent definition describing how to parse a feed of a given
/// format (xml/csv/json) into the internal product model. A <see cref="MerchantFeed"/>
/// selects one of these instead of defining its own parsing rules.
/// </summary>
public class FeedSchema
{
    public int      Id               { get; set; }
    public string   Name             { get; set; } = string.Empty;

    /// <summary>xml | csv | json</summary>
    public string   Format           { get; set; } = string.Empty;

    public string?  Description      { get; set; }

    /// <summary>
    /// JSON document describing how to locate items and map fields for this format.
    /// Structure is interpreted by the matching <c>IFeedParser</c> implementation
    /// (XPath for xml, column names for csv, JSON path for json).
    /// </summary>
    public string   FieldMappingsJson{ get; set; } = "{}";

    public bool     IsBuiltIn        { get; set; }

    public DateTime CreatedAt        { get; set; }
    public DateTime UpdatedAt        { get; set; }
}
