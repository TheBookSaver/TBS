using TBS.Web.Api.Services;
using TBS.Web.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace TBS.Web.Api.Controllers;

/// <summary>Published ECB reference rates for display-only conversion.</summary>
[ApiController]
[Route("api/fx")]
public class FxController(FxRateService fx) : ControllerBase
{
    /// <summary>
    /// Current rates.
    ///
    /// Identical for every visitor, so it is cached aggressively at the edge.
    /// This is the whole reason conversion is not applied server-side to
    /// prices: one shared rates response plus client-side arithmetic keeps
    /// search and product pages cacheable, where per-currency conversion would
    /// multiply the cache by the number of supported currencies.
    ///
    /// The window is short relative to the daily publication cadence, so a new
    /// ECB rate reaches visitors well within the day it is published.
    /// </summary>
    [HttpGet("rates")]
    [ResponseCache(Duration = 900, Location = ResponseCacheLocation.Any)]
    public async Task<ActionResult<FxRatesDto>> GetRates(CancellationToken ct)
    {
        return Ok(await fx.GetRatesAsync(ct));
    }
}
