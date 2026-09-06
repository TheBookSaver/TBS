using TBS.DataModel.Models;

namespace TBS.DataAccess.ClickHouse
{
    public interface IProductCoreMappingRepository
    {
        Task InsertBatchAsync(IReadOnlyCollection<ProductCoreMapping> mappings, CancellationToken ct = default);
    }
}
