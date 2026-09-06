using TBS.DataModel;
using TBS.DataModel.Models.Merchant;
using TBS.DataModel.Models.Product;
using TBS.FeedEngine.Abstractions;

namespace TBS.FeedEngine.Parsers;

/// <summary>
/// Not yet implemented: deferred until a real CSV sample feed is available to validate against
/// (CsvHelper is already referenced and ready to use once field mapping conventions are confirmed).
/// </summary>
public class CsvFeedParser : IFeedParser
{
    public string SupportedFormat => "CSV";

#pragma warning disable CS1998 // no await needed; signature must match IFeedParser
    public async IAsyncEnumerable<Result<MerchantProduct>> ParseAsync(
        Stream source, int merchantId, FeedSchema schema,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        throw new NotImplementedException(
            "CSV feed parsing is not yet implemented. Implement using CsvHelper once a real merchant CSV sample feed is available.");
#pragma warning restore CS1998
#pragma warning disable CS0162 // unreachable code required to satisfy iterator method signature
        yield break;
#pragma warning restore CS0162
    }
}
