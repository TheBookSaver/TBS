using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TBS.DataModel.Models.Merchant;

namespace TBS.DataAccess.PostgreSQL
{
    public interface IFeedSchemaRepository
    {
        Task<IReadOnlyList<FeedSchema>> GetAllAsync(CancellationToken ct = default);
        Task<FeedSchema?> GetByIdAsync(int id, CancellationToken ct = default);
        Task<IReadOnlyList<FeedSchema>> GetByFormatAsync(string format, CancellationToken ct = default);
        Task<int>  InsertAsync(FeedSchema schema, CancellationToken ct = default);
        Task       UpdateAsync(FeedSchema schema, CancellationToken ct = default);
        Task       DeleteAsync(int id, CancellationToken ct = default);
    }
}
