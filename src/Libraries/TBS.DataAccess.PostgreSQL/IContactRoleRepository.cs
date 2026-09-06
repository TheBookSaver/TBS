using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TBS.DataModel.Models.Merchant;

namespace TBS.DataAccess.PostgreSQL
{
    public interface IContactRoleRepository
    {
        Task<IReadOnlyList<ContactRole>> GetAllAsync(CancellationToken ct = default);
        Task<int>  InsertAsync(ContactRole role, CancellationToken ct = default);
        Task       UpdateAsync(ContactRole role, CancellationToken ct = default);
        Task       DeleteAsync(int id, CancellationToken ct = default);
    }
}
