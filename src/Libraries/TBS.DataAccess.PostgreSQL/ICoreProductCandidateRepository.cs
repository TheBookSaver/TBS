using TBS.DataModel.Models;

namespace TBS.DataAccess.PostgreSQL
{
    public interface ICoreProductCandidateRepository
    {
        Task<CoreProductCandidate?> GetByIsbnAsync(string isbn13, CancellationToken ct = default);

        /// <summary>Same simple brand/category blocking strategy as ICoreProductRepository.GetCandidatesAsync.</summary>
        Task<IReadOnlyList<CoreProductCandidate>> GetCandidatesAsync(
            string? category, int limit = 200, CancellationToken ct = default);

        Task<int> InsertAsync(CoreProductCandidate candidate, CancellationToken ct = default);

        /// <summary>Increments contributing_merchant_count by 1 and returns the new count.</summary>
        Task<int> IncrementContributingCountAsync(int candidateId, CancellationToken ct = default);

        /// <summary>Candidates still PendingReview whose contributing_merchant_count >= threshold - ready for auto-promotion.</summary>
        Task<IReadOnlyList<CoreProductCandidate>> GetReadyForAutoPromotionAsync(
            int minContributingMerchantCount, CancellationToken ct = default);

        Task SetStatusAsync(int candidateId, CandidateStatus status, CancellationToken ct = default);
    }
}
