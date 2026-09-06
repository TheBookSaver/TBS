using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TBS.DataModel.Models.Site;

namespace TBS.DataAccess.PostgreSQL
{
    public interface ISiteVersionRepository
    {
        Task<IReadOnlyList<SiteVersion>> GetAllAsync(CancellationToken ct = default);
        Task InsertAsync(SiteVersion siteVersion, CancellationToken ct = default);
        Task UpdateAsync(SiteVersion siteVersion, CancellationToken ct = default);
        Task DeleteAsync(string code, CancellationToken ct = default);
    }
}
