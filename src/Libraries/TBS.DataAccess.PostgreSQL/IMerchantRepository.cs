using System;
using System.Collections.Generic;
using System.Text;
using TBS.DataModel.Models.Merchant;

namespace TBS.DataAccess.PostgreSQL
{
    public interface IMerchantRepository
    {
        Task<IReadOnlyList<Merchant>> GetActiveAsync(CancellationToken ct = default);
        Task<IReadOnlyList<Merchant>> GetAllAsync(CancellationToken ct = default);
        Task<Merchant?>               GetByIdAsync(int id, CancellationToken ct = default);
        Task<int>                     InsertAsync(Merchant merchant, CancellationToken ct = default);
        Task                          UpdateAsync(Merchant merchant, CancellationToken ct = default);
        Task                          DeleteAsync(int id, CancellationToken ct = default);
    }
}
