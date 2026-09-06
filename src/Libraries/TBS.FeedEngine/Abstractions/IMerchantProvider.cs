using TBS.DataModel;
using TBS.DataModel.Models.Merchant;
using TBS.DataModel.Models.Product;

namespace TBS.FeedEngine.Abstractions;

public interface IMerchantProvider
{
    string ProviderType { get; }

    IAsyncEnumerable<Result<MerchantProduct>> FetchAndParseAsync(
        Merchant merchant, CancellationToken ct = default);
}
