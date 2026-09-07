using TBS.Web.DataAccess.Models;

namespace TBS.Web.DataAccess;

/// <summary>
/// Cookie and analytics consent. Every write appends; nothing is ever updated,
/// because the record is the evidence that consent was given.
/// </summary>
public interface IConsentRepository
{
    /// <summary>
    /// The effective decision for a subject, or null if they have never chosen.
    /// Null must be treated as "no consent" — non-essential cookies stay off.
    /// </summary>
    Task<ConsentRecord?> GetLatestAsync(Guid subjectId, CancellationToken ct = default);

    Task RecordAsync(ConsentRecord record, CancellationToken ct = default);

    /// <summary>
    /// Attributes a subject's prior anonymous decisions to a user after sign-in.
    /// Backfills history rather than inserting a new decision, so the original
    /// grant timestamps — the part that carries evidentiary weight — survive.
    /// </summary>
    Task LinkSubjectToUserAsync(Guid subjectId, Guid userId, CancellationToken ct = default);
}
