using TBS.DataModel;
using TBS.DataModel.Models.Merchant;
using TBS.DataModel.Models.Product;

namespace TBS.FeedEngine.Abstractions;

public interface IFeedParser
{
    /// <summary>CSV | XML | JSON - matches FeedSchema.Format</summary>
    string SupportedFormat { get; }

    /// <summary>
    /// Parses <paramref name="source"/> into products using the field mappings declared on
    /// <paramref name="schema"/>. The same parser instance is reused across any merchant whose
    /// feed references a schema of this parser's <see cref="SupportedFormat"/>.
    /// </summary>
    IAsyncEnumerable<Result<MerchantProduct>> ParseAsync(
        Stream source, int merchantId, FeedSchema schema, CancellationToken ct = default);
}
