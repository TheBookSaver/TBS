using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;
using TBS.DataModel.Models;

namespace TBS.DataAccess.PostgreSQL;

public interface ICoverCandidateRepository
{
    /// <summary>
    /// Candidates for one core product in selection_rank order, lowest first. Candidates
    /// whose merchant denies re-hosting are returned too: the permission gate decides, not
    /// the query, so a rejection stays visible and attributable.
    /// </summary>
    Task<IReadOnlyList<CoreProductCoverCandidate>> GetCandidatesAsync(int coreProductId, CancellationToken ct = default);

    /// <summary>Merchant ids permitting cover re-hosting (ADR-0028).</summary>
    Task<IReadOnlySet<int>> GetRehostingPermittedMerchantIdsAsync(CancellationToken ct = default);

    /// <summary>
    /// Next batch of core product ids that have at least one cover candidate, keyset-paged by
    /// id. Note this is id order, NOT the demand order ADR-0028 asks for - no popularity
    /// signal exists yet to order by.
    /// </summary>
    Task<IReadOnlyList<int>> GetNextProductIdsAsync(int afterCoreProductId, int limit, CancellationToken ct = default);

    /// <summary>
    /// Derives cover candidates from correlated merchant_products rows, keyset-paged by
    /// merchant_products.id. Idempotent: re-running over the same page inserts nothing.
    ///
    /// This lives in the Images domain rather than in the correlation pipeline deliberately.
    /// merchant_products already carries core_product_id, merchant_id and image_link on one
    /// row, so harvesting needs no change to correlation and no new cross-service contract.
    /// </summary>
    Task<CoverCandidateHarvestResult> HarvestCandidatesAsync(long afterMerchantProductId, int limit, CancellationToken ct = default);

    /// <summary>Records the cover actually stored for a product. Upsert: re-acquisition replaces.</summary>
    Task RecordAcquisitionAsync(CoreProductCover cover, CancellationToken ct = default);

    /// <summary>Flags or unflags a candidate. Flagging does not delete stored bytes - the caller does that.</summary>
    Task SetTakedownAsync(int candidateId, bool takenDown, string? reason, CancellationToken ct = default);

    /// <summary>Admin view: candidates currently flagged for takedown.</summary>
    Task<IReadOnlyList<CoreProductCoverView>> GetTakenDownAsync(int limit = 500, CancellationToken ct = default);

    /// <summary>Admin view: covers stored despite carrying copyright metadata, newest first.</summary>
    Task<IReadOnlyList<CoreProductCoverView>> GetCopyrightImportedAsync(int limit = 500, CancellationToken ct = default);

    /// <summary>
    /// Stored covers whose candidate has since been flagged for takedown, i.e. bytes still on
    /// disk that should not be. Setting the flag in the admin tool only records the decision;
    /// this is how the decision reaches the storage volume, which only the Images service can
    /// touch.
    /// </summary>
    Task<IReadOnlyList<CoverTakedownPending>> GetCoversPendingTakedownAsync(int limit = 200, CancellationToken ct = default);

    /// <summary>Removes the stored-cover record after its bytes have been deleted.</summary>
    Task DeleteAcquisitionAsync(int coreProductId, CancellationToken ct = default);
}

/// <param name="CoreProductId">Product whose stored bytes must be removed.</param>
/// <param name="CoverCandidateId">The flagged candidate that triggered the takedown.</param>
public sealed record CoverTakedownPending(int CoreProductId, int CoverCandidateId);

/// <param name="LastMerchantProductId">Highest merchant_products.id scanned, for the next keyset page.</param>
/// <param name="Inserted">Rows actually added; zero when the page held only already-known candidates.</param>
public sealed record CoverCandidateHarvestResult(long LastMerchantProductId, int Inserted);

public class CoverCandidateRepository(
    IConfiguration configuration,
    ILogger<CoverCandidateRepository> logger) : ICoverCandidateRepository
{
    static CoverCandidateRepository() => PostgreSqlDataAccessInitializer.Ensure();

    private NpgsqlConnection CreateConnection() =>
        new(configuration.GetConnectionString("PostgreSQL"));

    public async Task<IReadOnlyList<CoreProductCoverCandidate>> GetCandidatesAsync(
        int coreProductId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT id, core_product_id, merchant_id, source_url, selection_rank,
                   taken_down, taken_down_at, taken_down_reason,
                   created_at, updated_at
            FROM   core_product_cover_candidates
            WHERE  core_product_id = @CoreProductId
              AND  taken_down = FALSE
            ORDER  BY selection_rank, id
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var rows = await conn.QueryAsync<CoreProductCoverCandidate>(sql, new { CoreProductId = coreProductId });
        return rows.ToList();
    }

    public async Task<IReadOnlySet<int>> GetRehostingPermittedMerchantIdsAsync(CancellationToken ct = default)
    {
        const string sql = "SELECT id FROM merchants WHERE cover_rehosting_permitted = TRUE";

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var ids = await conn.QueryAsync<int>(sql);
        var set = ids.ToHashSet();

        logger.LogDebug("{Count} merchants permit cover re-hosting", set.Count);
        return set;
    }

    public async Task<IReadOnlyList<int>> GetNextProductIdsAsync(
        int afterCoreProductId, int limit, CancellationToken ct = default)
    {
        // Keyset on a unique, monotonic column with a strict '>' and an explicit ORDER BY,
        // per ADR-0026 - the pattern that avoids the boundary-timestamp row loss recorded in
        // docs/audit-findings.md 2.2.
        const string sql = """
            SELECT   DISTINCT core_product_id
            FROM     core_product_cover_candidates
            WHERE    core_product_id > @After
            ORDER    BY core_product_id
            LIMIT    @Limit
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var ids = await conn.QueryAsync<int>(sql, new { After = afterCoreProductId, Limit = limit });
        return ids.ToList();
    }

    public async Task<CoverCandidateHarvestResult> HarvestCandidatesAsync(
        long afterMerchantProductId, int limit, CancellationToken ct = default)
    {
        // The page CTE is scanned by keyset on the primary key, and the watermark advances on
        // the page's max id rather than on inserted rows - otherwise a page containing no new
        // candidates would stall the scan forever.
        //
        // selection_rank is left at 0 for every candidate. ADR-0028 states the selection
        // algorithm is deliberately unspecified, so assigning a rank here would be inventing
        // a decision that has not been made; fall-through order is currently id order.
        const string sql = """
            WITH page AS (
                SELECT id, core_product_id, merchant_id, image_link
                FROM   merchant_products
                WHERE  id > @After
                ORDER  BY id
                LIMIT  @Limit
            ),
            ins AS (
                INSERT INTO core_product_cover_candidates
                    (core_product_id, merchant_id, source_url, selection_rank)
                SELECT p.core_product_id, p.merchant_id, btrim(p.image_link), 0
                FROM   page p
                WHERE  p.core_product_id IS NOT NULL
                  AND  p.image_link IS NOT NULL
                  AND  btrim(p.image_link) <> ''
                ON CONFLICT DO NOTHING
                RETURNING 1
            )
            SELECT COALESCE((SELECT MAX(id) FROM page), @After) AS LastMerchantProductId,
                   (SELECT COUNT(*) FROM ins)::int             AS Inserted
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var result = await conn.QuerySingleAsync<CoverCandidateHarvestResult>(
            sql, new { After = afterMerchantProductId, Limit = limit });

        if (result.Inserted > 0)
            logger.LogInformation("Harvested {Count} new cover candidates", result.Inserted);

        return result;
    }

    public async Task RecordAcquisitionAsync(CoreProductCover cover, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(cover);

        const string sql = """
            INSERT INTO core_product_covers
                (core_product_id, cover_candidate_id, merchant_id, source_url,
                 had_copyright_metadata, metadata_bytes, acquired_at)
            VALUES
                (@CoreProductId, @CoverCandidateId, @MerchantId, @SourceUrl,
                 @HadCopyrightMetadata, @MetadataBytes, NOW())
            ON CONFLICT (core_product_id) DO UPDATE SET
                cover_candidate_id     = EXCLUDED.cover_candidate_id,
                merchant_id            = EXCLUDED.merchant_id,
                source_url             = EXCLUDED.source_url,
                had_copyright_metadata = EXCLUDED.had_copyright_metadata,
                metadata_bytes         = EXCLUDED.metadata_bytes,
                acquired_at            = EXCLUDED.acquired_at
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, cover);
    }

    public async Task SetTakedownAsync(int candidateId, bool takenDown, string? reason, CancellationToken ct = default)
    {
        const string sql = """
            UPDATE core_product_cover_candidates
            SET    taken_down        = @TakenDown,
                   taken_down_at     = CASE WHEN @TakenDown THEN NOW() ELSE NULL END,
                   taken_down_reason = CASE WHEN @TakenDown THEN @Reason ELSE NULL END
            WHERE  id = @Id
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, new { Id = candidateId, TakenDown = takenDown, Reason = reason });

        logger.LogInformation(
            "Cover candidate {CandidateId} takedown set to {TakenDown}", candidateId, takenDown);
    }

    public async Task<IReadOnlyList<CoreProductCoverView>> GetTakenDownAsync(
        int limit = 500, CancellationToken ct = default)
    {
        // Left join the stored cover: a candidate can be flagged before or after it was
        // ever the one actually stored, and the operator needs to see both cases.
        const string sql = """
            SELECT c.id                       AS CoverCandidateId,
                   c.core_product_id          AS CoreProductId,
                   c.merchant_id              AS MerchantId,
                   c.source_url               AS SourceUrl,
                   c.taken_down               AS TakenDown,
                   c.taken_down_reason        AS TakenDownReason,
                   COALESCE(v.had_copyright_metadata, FALSE) AS HadCopyrightMetadata,
                   COALESCE(v.metadata_bytes, 0)             AS MetadataBytes,
                   COALESCE(v.acquired_at, c.created_at)     AS AcquiredAt,
                   COALESCE(p.name, '')       AS ProductName,
                   COALESCE(m.name, '')       AS MerchantName
            FROM   core_product_cover_candidates c
            LEFT   JOIN core_product_covers v ON v.cover_candidate_id = c.id
            LEFT   JOIN core_products       p ON p.id = c.core_product_id
            LEFT   JOIN merchants           m ON m.id = c.merchant_id
            WHERE  c.taken_down = TRUE
            ORDER  BY c.taken_down_at DESC NULLS LAST
            LIMIT  @Limit
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var rows = await conn.QueryAsync<CoreProductCoverView>(sql, new { Limit = limit });
        return rows.ToList();
    }

    public async Task<IReadOnlyList<CoreProductCoverView>> GetCopyrightImportedAsync(
        int limit = 500, CancellationToken ct = default)
    {
        const string sql = """
            SELECT v.core_product_id          AS CoreProductId,
                   v.cover_candidate_id       AS CoverCandidateId,
                   v.merchant_id              AS MerchantId,
                   v.source_url               AS SourceUrl,
                   v.had_copyright_metadata   AS HadCopyrightMetadata,
                   v.metadata_bytes           AS MetadataBytes,
                   v.acquired_at              AS AcquiredAt,
                   COALESCE(c.taken_down, FALSE) AS TakenDown,
                   c.taken_down_reason        AS TakenDownReason,
                   COALESCE(p.name, '')       AS ProductName,
                   COALESCE(m.name, '')       AS MerchantName
            FROM   core_product_covers v
            LEFT   JOIN core_product_cover_candidates c ON c.id = v.cover_candidate_id
            LEFT   JOIN core_products p ON p.id = v.core_product_id
            LEFT   JOIN merchants     m ON m.id = v.merchant_id
            WHERE  v.had_copyright_metadata = TRUE
            ORDER  BY v.acquired_at DESC
            LIMIT  @Limit
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var rows = await conn.QueryAsync<CoreProductCoverView>(sql, new { Limit = limit });
        return rows.ToList();
    }

    public async Task<IReadOnlyList<CoverTakedownPending>> GetCoversPendingTakedownAsync(
        int limit = 200, CancellationToken ct = default)
    {
        const string sql = """
            SELECT v.core_product_id    AS CoreProductId,
                   v.cover_candidate_id AS CoverCandidateId
            FROM   core_product_covers v
            JOIN   core_product_cover_candidates c ON c.id = v.cover_candidate_id
            WHERE  c.taken_down = TRUE
            ORDER  BY c.taken_down_at
            LIMIT  @Limit
            """;

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var rows = await conn.QueryAsync<CoverTakedownPending>(sql, new { Limit = limit });
        return rows.ToList();
    }

    public async Task DeleteAcquisitionAsync(int coreProductId, CancellationToken ct = default)
    {
        const string sql = "DELETE FROM core_product_covers WHERE core_product_id = @CoreProductId";

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(sql, new { CoreProductId = coreProductId });
    }
}
