using System.Security.Claims;
using System.Security.Cryptography;
using TBS.DataAccess.ClickHouse;
using TBS.Web.Api.Services;
using TBS.DataModel.Models.Merchant;
using Microsoft.AspNetCore.Mvc;

namespace TBS.Web.Api.Controllers;

/// <summary>
/// Outbound affiliate redirect. The only implementation — TBS.Services.CoreApi carried an
/// older copy until it was removed, and a second one must not reappear: two
/// redirects that can drift in how they attribute a click is how commission is
/// lost without anyone noticing.
///
/// Links go to /out/{productId}/{merchantId} rather than to the merchant
/// directly, for three reasons: attribution (feed URLs carry unfilled
/// {transaction_id} placeholders, so a direct link sends the literal
/// placeholder), resilience (affiliate credentials and redirector domains
/// change, so assembling the URL at click time makes that a settings update
/// rather than a rewrite of every stored row), and measurement (an independent
/// record of the price actually shown, to reconcile against network reports).
///
/// The UI must render these links with rel="nofollow sponsored", and /out/ must
/// be disallowed in robots.txt so crawl budget is not spent on redirects.
/// </summary>
[ApiController]
[Route("out")]
public class OutController(
    IClickEventRepository offers,
    MerchantDirectory merchantDirectory,
    ConsentService consentService,
    ClickTrackingQueue clickQueue,
    IpHasher ipHasher,
    ILogger<OutController> logger) : ControllerBase
{
    [HttpGet("{productId:int}/{merchantId:int}")]
    public async Task<IActionResult> RedirectToMerchant(
        int productId, int merchantId, CancellationToken ct)
    {
        var offer = await offers.GetOfferAsync(productId, merchantId, ct);
        if (offer is null)
        {
            logger.LogWarning("Click for unknown offer: product={ProductId} merchant={MerchantId}",
                productId, merchantId);
            return NotFound();
        }

        var merchants = await merchantDirectory.GetAllAsync(ct);

        if (!merchants.TryGetValue(merchantId, out var merchant) || !merchant.PublishingActive)
            return NotFound();

        var clickId = Guid.NewGuid();

        // Short, time-ordered, URL-safe token for the affiliate network's sub-ID
        // field. Kept separate from the GUID primary key because networks impose
        // inconsistent and often short length limits, and a rejected sub-ID
        // means an unattributable conversion.
        var clickToken = GenerateClickToken();
        var transactionId = $"{clickToken}-{productId}-{merchantId}";

        var destination = BuildDestinationUrl(merchant, offer.Value.MerchantUrl, transactionId);

        if (destination is null)
        {
            logger.LogWarning("No destination URL for product={ProductId} merchant={MerchantId}",
                productId, merchantId);
            return NotFound();
        }

        await EnqueueClickAsync(clickId, clickToken, productId, merchant, offer.Value, ct);

        // 302, not 301. A permanent redirect would be cached by the browser and
        // by intermediaries, so subsequent clicks would never reach this
        // endpoint and would go unrecorded — silently losing attribution and
        // therefore commission.
        return Redirect(destination);
    }

    private async Task EnqueueClickAsync(
        Guid clickId,
        string clickToken,
        int productId,
        Merchant merchant,
        MerchantOffer offer,
        CancellationToken ct)
    {
        var consent = await consentService.GetAsync(HttpContext, ct);

        // The click record itself is NOT gated on consent, and that distinction
        // matters. PECR governs storing or reading information on the user's
        // device; a server-side record of an outbound click sets no cookie and
        // is necessary to be paid for the referral, which is a legitimate
        // interest and a contractual necessity.
        //
        // What IS gated is the analytics session id, because that value comes
        // from a non-essential cookie. Without consent the click is still
        // recorded and still reconcilable — it simply cannot be tied to a
        // browsing session.
        var sessionId = consent.Analytics
            ? Request.Cookies[TbsCookies.AnalyticsSession]
            : null;

        var epoch = IpHasher.CurrentEpoch();
        var ipHash = ipHasher.Hash(HttpContext.Connection.RemoteIpAddress?.ToString(), epoch);

        Guid? userId = null;
        if (User.Identity?.IsAuthenticated == true
            && Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsed))
        {
            userId = parsed;
        }

        clickQueue.Enqueue(new PendingClick(
            ClickId: clickId,
            ClickToken: clickToken,
            ProductId: productId,
            MerchantId: merchant.Id,
            ExternalId: offer.ExternalId,
            Price: offer.Price,
            Currency: offer.Currency,
            UserId: userId,
            IpHash: ipHash,
            SaltEpoch: ipHash is null ? null : epoch,
            CountryCode: Request.Cookies[TbsCookies.Region],
            SessionId: sessionId,
            UserAgent: Request.Headers.UserAgent.ToString(),
            Referrer: Request.Headers.Referer.ToString()));
    }

    /// <summary>
    /// Assembles the outbound URL, preferring the merchant's affiliate template
    /// and falling back to the feed link.
    /// </summary>
    private static string? BuildDestinationUrl(
        Merchant merchant, string merchantUrl, string transactionId)
    {
        if (string.IsNullOrWhiteSpace(merchantUrl)) return null;

        var destination = string.IsNullOrWhiteSpace(merchant.AffiliateUrlTemplate)
            // No template configured: use the feed link, but still substitute
            // placeholders so we never send the literal "{transaction_id}".
            ? SubstitutePlaceholders(merchantUrl, transactionId)
            : merchant.AffiliateUrlTemplate
                .Replace("{url}", Uri.EscapeDataString(merchantUrl), StringComparison.Ordinal)
                .Replace("{transaction_id}", Uri.EscapeDataString(transactionId), StringComparison.Ordinal)
                .Replace("{affiliate_name}", Uri.EscapeDataString("thebooksaver"), StringComparison.Ordinal);

        return IsSafeRedirectTarget(destination) ? destination : null;
    }

    /// <summary>
    /// Whether a value is safe to put in a Location header.
    ///
    /// Both inputs to the destination are externally supplied: merchantUrl comes
    /// from a merchant feed and AffiliateUrlTemplate is operator-entered. The
    /// legacy code redirected to whatever they produced, so a compromised or
    /// careless feed could send visitors anywhere. See docs/audit-findings.md
    /// section 2.6.
    ///
    /// Checking absoluteness alone is not enough, which is the subtle part:
    /// Uri.TryCreate with UriKind.Absolute happily accepts "javascript:alert(1)"
    /// as scheme "javascript", and treats "//evil.example/path" as a
    /// protocol-relative reference. The scheme has to be asserted explicitly.
    /// </summary>
    private static bool IsSafeRedirectTarget(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }

    /// <summary>
    /// Replaces placeholders in a feed-supplied URL, in both raw and
    /// percent-encoded form — feeds deliver these encoded inside a wrapper URL.
    /// </summary>
    private static string SubstitutePlaceholders(string url, string transactionId)
    {
        var encoded = Uri.EscapeDataString(transactionId);

        return url
            .Replace("%7Btransaction_id%7D", encoded, StringComparison.OrdinalIgnoreCase)
            .Replace("{transaction_id}", encoded, StringComparison.Ordinal)
            .Replace("%7Baffiliate_name%7D", "thebooksaver", StringComparison.OrdinalIgnoreCase)
            .Replace("{affiliate_name}", "thebooksaver", StringComparison.Ordinal);
    }

    /// <summary>
    /// Time-ordered, URL-safe token. Sortable by creation time, which keeps the
    /// ClickHouse sort key efficient, and short enough to stay well inside the
    /// sub-ID length limits networks impose inconsistently.
    /// </summary>
    private static string GenerateClickToken()
    {
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var random = RandomNumberGenerator.GetBytes(6);

        return $"{timestamp:x}{Convert.ToHexString(random).ToLowerInvariant()}";
    }
}
