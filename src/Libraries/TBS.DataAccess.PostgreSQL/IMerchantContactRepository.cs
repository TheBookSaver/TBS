using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TBS.DataModel.Models.Merchant;

namespace TBS.DataAccess.PostgreSQL
{
    public interface IMerchantContactRepository
    {
        Task<IReadOnlyList<MerchantContact>> GetByMerchantIdAsync(int merchantId, CancellationToken ct = default);
        Task<int>  InsertAsync(MerchantContact contact, CancellationToken ct = default);
        Task       UpdateAsync(MerchantContact contact, CancellationToken ct = default);
        Task       DeleteAsync(int id, CancellationToken ct = default);
    }
}
