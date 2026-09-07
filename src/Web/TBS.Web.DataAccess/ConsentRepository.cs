using TBS.Web.DataAccess.Models;
using Dapper;

namespace TBS.Web.DataAccess;

/// <inheritdoc cref="IConsentRepository"/>
public sealed class ConsentRepository(WebConnectionFactory connections) : IConsentRepository
{
    static ConsentRepository() => WebDataAccessInitializer.Ensure();

    public async Task<ConsentRecord?> GetLatestAsync(Guid subjectId, CancellationToken ct = default)
    {
        // Served by ix_consent_records_subject_granted, so the append-only
        // design costs nothing on the read path even as history accumulates.
        const string sql = """
            SELECT id, subject_id, user_id, policy_version, analytics, marketing,
                   country_code, user_agent, granted_at
            FROM web.consent_records
            WHERE subject_id = @SubjectId
            ORDER BY granted_at DESC
            LIMIT 1
            """;

        await using var conn = connections.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<ConsentRecord>(
            new CommandDefinition(sql, new { SubjectId = subjectId }, cancellationToken: ct));
    }

    public async Task RecordAsync(ConsentRecord record, CancellationToken ct = default)
    {
        // Insert only. There is deliberately no update path: overwriting a
        // previous decision would destroy the audit trail the regulation
        // requires us to be able to produce.
        const string sql = """
            INSERT INTO web.consent_records
                (subject_id, user_id, policy_version, analytics, marketing,
                 country_code, user_agent)
            VALUES
                (@SubjectId, @UserId, @PolicyVersion, @Analytics, @Marketing,
                 @CountryCode, @UserAgent)
            """;

        await using var conn = connections.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(sql, record, cancellationToken: ct));
    }

    public async Task LinkSubjectToUserAsync(Guid subjectId, Guid userId, CancellationToken ct = default)
    {
        const string sql = """
            UPDATE web.consent_records
            SET user_id = @UserId
            WHERE subject_id = @SubjectId AND user_id IS NULL
            """;

        await using var conn = connections.CreateConnection();
        await conn.ExecuteAsync(
            new CommandDefinition(sql, new { SubjectId = subjectId, UserId = userId }, cancellationToken: ct));
    }
}
