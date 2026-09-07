using TBS.Web.Api.Services;
using TBS.Web.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace TBS.Web.Api.Controllers;

/// <summary>
/// Region and display-currency preference.
///
/// Uncacheable: the response reflects one visitor's cookie and detected
/// location, and a shared cache would hand it to the next person.
/// </summary>
[ApiController]
[Route("api/region")]
public class RegionController(RegionService region) : ControllerBase
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public ActionResult<RegionStateDto> Get()
    {
        return Ok(region.Resolve(HttpContext));
    }

    /// <summary>
    /// Records an explicit choice.
    ///
    /// Once set, it takes precedence over geolocation permanently — a visitor
    /// who deliberately switched region must never be moved back by detection
    /// on a later request, which is the most irritating failure mode of
    /// geo-aware sites.
    /// </summary>
    [HttpPost]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public ActionResult<RegionStateDto> Post([FromBody] SaveRegionRequest request)
    {
        return Ok(region.Save(HttpContext, request));
    }
}
