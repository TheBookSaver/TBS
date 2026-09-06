using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TBS.DataModel.Models.Merchant;

namespace TBS.DataAccess.PostgreSQL
{
    public interface IMerchantFeedRepository
    {
        Task<IReadOnlyList<MerchantFeed>> GetAllFeedsAsync(CancellationToken ct = default);
        Task<IReadOnlyList<MerchantFeed>> GetByMerchantIdAsync(int merchantId, CancellationToken ct = default);
        Task<int>  InsertAsync(MerchantFeed feed, CancellationToken ct = default);
        Task       UpdateAsync(MerchantFeed feed, CancellationToken ct = default);
        Task       DeleteAsync(int id, CancellationToken ct = default);
    }
}
