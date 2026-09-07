using TBS.Services.CoreApi.Contracts;
using TBS.DataAccess.PostgreSQL;
using Microsoft.AspNetCore.Mvc;

namespace TBS.Services.CoreApi.Controllers;

/// <summary>
/// Merchant metadata for the Web GUI.
///
/// Offer/price queries against ClickHouse return a bare <c>merchant_id</c>. The GUI
/// fetches this list once and caches it, resolving ids to names/logos client-side.
/// That keeps the cost O(merchant count) rather than O(product count) — important
/// because the product catalogue is expected to reach hundreds of millions of rows
/// while merchants remain a small, slow-changing set.
///
/// A ClickHouse dictionary over the same PostgreSQL source was considered as an
/// alternative, resolving these fields inline in offer queries via dictGet. It was
/// rejected for the serving path: a dictGet miss returns an empty string rather than
/// an error, so a de-listed or unknown merchant would render blank instead of being
/// excluded, and PublishingActive enforcement would become a string-emptiness test.
/// It remains a reasonable option for analytics queries inside ClickHouse.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class MerchantsController(IMerchantRepository merchantRepository) : ControllerBase
{
    /// <summary>
    /// How long clients and shared caches may reuse a merchant response. Merchant data
    /// changes rarely; this is deliberately aligned with the ClickHouse dictionary's
    /// LIFETIME so both lookup paths converge on an edit at roughly the same time.
    /// </summary>
    private const int CacheSeconds = 300;

    /// <summary>
    /// Returns all publishable merchants. Intended to be fetched once per session and cached.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<MerchantSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<MerchantSummaryDto>>> GetAll(CancellationToken ct)
    {
        var merchants = await merchantRepository.GetAllAsync(ct);

        var result = merchants
            .Where(m => m.PublishingActive)
            .OrderBy(m => m.Name)
            .Select(ToSummary)
            .ToList();

        SetCacheHeaders();
        return Ok(result);
    }

    /// <summary>
    /// Returns a single merchant. Useful when the GUI encounters an id that is missing
    /// from its cached list (e.g. a merchant added since the cache was populated).
    /// </summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(MerchantSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MerchantSummaryDto>> GetById(int id, CancellationToken ct)
    {
        var merchant = await merchantRepository.GetByIdAsync(id, ct);

        if (merchant is null || !merchant.PublishingActive)
            return NotFound();

        SetCacheHeaders();
        return Ok(ToSummary(merchant));
    }

    [HttpPost]
    public IActionResult Create([FromBody] object dto) => Created(string.Empty, null); // TODO

    [HttpPut("{id}")]
    public IActionResult Update(string id, [FromBody] object dto) => Ok(); // TODO

    [HttpPost("{id}/trigger-feed")]
    public IActionResult TriggerFeed(string id) => Accepted(); // TODO: signal TBS.Services.MerchantFeed

    private void SetCacheHeaders() =>
        Response.Headers.CacheControl = $"public, max-age={CacheSeconds}";

    /// <summary>
    /// Projects the internal domain model onto the public contract. Optional fields are
    /// normalised to empty strings so the GUI never has to null-check.
    /// </summary>
    private static MerchantSummaryDto ToSummary(TBS.DataModel.Models.Merchant.Merchant m) => new()
    {
        Id         = m.Id,
        Name       = m.Name,
        Slogan     = m.Slogan     ?? string.Empty,
        WebsiteUrl = m.WebsiteUrl ?? string.Empty,
        LogoUrl    = m.LogoUrl    ?? string.Empty,
        Countries  = m.Countries,
    };
}
