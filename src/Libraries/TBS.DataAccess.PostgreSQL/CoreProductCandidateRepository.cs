using TBS.DataModel.Models;
using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace TBS.DataAccess.PostgreSQL;

public class CoreProductCandidateRepository(
    IConfiguration configuration,
    ILogger<CoreProductCandidateRepository> logger) : ICoreProductCandidateRepository
{
    static CoreProductCandidateRepository() => PostgreSqlDataAccessInitializer.Ensure();

    private NpgsqlConnection CreateConnection() =>
        new(configuration.GetConnectionString("PostgreSQL"));

    public async Task<CoreProductCandidate?> GetByIsbnAsync(string isbn13, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(isbn13))
            return null;

        const string sql = """
            SELECT * FROM core_product_candidates
            WHERE  isbn13 = @Isbn13 AND status = 0
            LIMIT  1
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<CoreProductCandidate>(sql, new { Isbn13 = isbn13 });
    }

    public async Task<IReadOnlyList<CoreProductCandidate>> GetCandidatesAsync(
        string? category, int limit = 200, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(category))
            return [];

        const string sql = """
            SELECT * FROM core_product_candidates
            WHERE  status = 0 AND category = @Category
            LIMIT  @Limit
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var results = await conn.QueryAsync<CoreProductCandidate>(sql, new { Category = category, Limit = limit });
        return results.ToList();
    }

    public async Task<int> InsertAsync(CoreProductCandidate candidate, CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO core_product_candidates
                (title, isbn13, publisher, category, cover_image_url, description, contributing_merchant_count, status)
            VALUES
                (@Title, @Isbn13, @Publisher, @Category, @CoverImageUrl, @Description, @ContributingMerchantCount, @Status)
            RETURNING id
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var newId = await conn.ExecuteScalarAsync<int>(sql, new
        {
            candidate.Title,
            candidate.Isbn13,
            candidate.Publisher,
            candidate.Category,
            candidate.CoverImageUrl,
            candidate.Description,
            candidate.ContributingMerchantCount,
            Status = (short)candidate.Status,
        });
        logger.LogInformation("Inserted new core product candidate {Id} ({Title})", newId, candidate.Title);
        return newId;
    }

    public async Task<int> IncrementContributingCountAsync(int candidateId, CancellationToken ct = default)
    {
        const string sql = """
            UPDATE core_product_candidates
            SET    contributing_merchant_count = contributing_merchant_count + 1
            WHERE  id = @CandidateId
            RETURNING contributing_merchant_count
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        return await conn.ExecuteScalarAsync<int>(sql, new { CandidateId = candidateId });
    }

    public async Task<IReadOnlyList<CoreProductCandidate>> GetReadyForAutoPromotionAsync(
        int minContributingMerchantCount, CancellationToken ct = default)
    {
        const string sql = """
            SELECT * FROM core_product_candidates
            WHERE  status = 0 AND contributing_merchant_count >= @MinCount
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var results = await conn.QueryAsync<CoreProductCandidate>(sql, new { MinCount = minContributingMerchantCount });
        return results.ToList();
    }

    public async Task SetStatusAsync(int candidateId, CandidateStatus status, CancellationToken ct = default)
    {
        const string sql = "UPDATE core_product_candidates SET status = @Status WHERE id = @Id";
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, new { Id = candidateId, Status = (short)status });
        logger.LogInformation("Candidate {Id} status set to {Status}", candidateId, status);
    }
}
