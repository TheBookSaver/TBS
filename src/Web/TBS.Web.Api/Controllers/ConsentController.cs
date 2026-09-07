using TBS.Web.Api.Services;
using TBS.Web.Contracts.Consent;
using Microsoft.AspNetCore.Mvc;

namespace TBS.Web.Api.Controllers;

/// <summary>
/// Cookie and analytics consent.
///
/// Responses are explicitly uncacheable: the state is per-visitor, and a
/// shared cache in front of this endpoint would hand one person's consent
/// decision to another.
/// </summary>
[ApiController]
[Route("api/consent")]
public class ConsentController(
    ConsentService consent,
    ILogger<ConsentController> logger) : ControllerBase
{
    /// <summary>
    /// Current decision. Returns all-false when nothing has been recorded,
    /// which the client must treat as "show the banner".
    /// </summary>
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<ConsentStateDto>> Get(CancellationToken ct)
    {
        var state = await consent.GetAsync(HttpContext, ct);
        return Ok(state);
    }

    /// <summary>
    /// Records a decision.
    ///
    /// Accepts, rejects and granular choices all arrive here identically —
    /// there is no separate "accept all" path. Rejection must be exactly as
    /// easy as acceptance, and giving acceptance its own privileged route is
    /// how that asymmetry creeps in.
    /// </summary>
    [HttpPost]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<ConsentStateDto>> Post(
        [FromBody] SaveConsentRequest request, CancellationToken ct)
    {
        var state = await consent.RecordAsync(HttpContext, request, ct);

        logger.LogInformation(
            "Consent recorded: analytics={Analytics} marketing={Marketing} version={Version}",
            state.Analytics, state.Marketing, state.PolicyVersion);

        return Ok(state);
    }
}
