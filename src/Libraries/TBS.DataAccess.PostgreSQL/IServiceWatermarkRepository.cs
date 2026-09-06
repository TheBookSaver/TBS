using System.Threading;
using System.Threading.Tasks;

namespace TBS.DataAccess.PostgreSQL
{
    public interface IServiceWatermarkRepository
    {
        Task<DateTime> GetAsync(string serviceName, CancellationToken ct = default);
        Task SetAsync(string serviceName, DateTime watermarkUtc, CancellationToken ct = default);
    }
}
