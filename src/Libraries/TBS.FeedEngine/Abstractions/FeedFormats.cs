namespace TBS.FeedEngine.Abstractions;

/// <summary>
/// Service keys identifying which <see cref="IFeedParser"/> implementation a
/// provider needs.
///
/// There are three parsers behind one interface, so a plain <c>IFeedParser</c>
/// injection would be ambiguous and would silently resolve to whichever was
/// registered last. These keys make the choice explicit at the point of
/// dependency rather than at the point of registration.
///
/// Values match <see cref="TBS.DataModel.Models.Merchant.FeedSchema.Format"/>
/// and <see cref="IFeedParser.SupportedFormat"/>.
/// </summary>
public static class FeedFormats
{
    public const string Xml = "XML";
    public const string Csv = "CSV";
    public const string Json = "JSON";
}
