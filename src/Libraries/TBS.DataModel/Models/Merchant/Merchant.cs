using System;
using System.Collections.Generic;
using System.Text;

namespace TBS.DataModel.Models.Merchant;

public class Merchant
{
    public int      Id               { get; set; }
    public string   Name             { get; set; } = string.Empty;
    public string?  Slogan           { get; set; }
    public string?  WebsiteUrl       { get; set; }
    public string?  LogoUrl          { get; set; }

    /// <summary>Target market codes (matching site_versions.code), or "ALL" for every country.</summary>
    public string[] Countries        { get; set; } = [];

    /// <summary>Read-only display helper for grids; not populated by Dapper (no setter).</summary>
    public string CountriesDisplay => Countries.Length == 0 ? string.Empty : string.Join(", ", Countries);

    public bool     ScrapingActive   { get; set; } = true;
    public bool     PublishingActive { get; set; } = true;

    /// <summary>
    /// Whether this merchant permits us to download and re-host its cover images (ADR-0028).
    /// Defaults to false: re-hosting is a stronger legal posture than hotlinking, so permission
    /// is granted explicitly per merchant rather than assumed. When false, TBS.Services.Images
    /// stores nothing for this merchant and the product falls back to an approved merchant's
    /// cover for the same work.
    /// </summary>
    public bool     CoverRehostingPermitted { get; set; }

    /// <summary>
    /// Affiliate URL template used by TBS.Services.CoreApi's /out redirect. Placeholders:
    /// {url} (URL-encoded destination), {transaction_id} (our click id), {affiliate_name}.
    /// Null falls back to the feed-supplied link.
    /// </summary>
    public string?  AffiliateUrlTemplate { get; set; }

    /// <summary>
    /// Query-string parameter the affiliate network echoes back as the sub-ID in
    /// conversion reports. Configurable because networks differ (pfx, sub1, aff_sub...).
    /// </summary>
    public string?  AffiliateSubIdParam  { get; set; }

    public string?  Notes            { get; set; }
    public string[] Tags             { get; set; } = [];

    public DateTime CreatedAt        { get; set; }
    public DateTime UpdatedAt        { get; set; }

    public List<SubMerchant>         SubMerchants { get; set; } = [];
    public List<MerchantContact>     Contacts     { get; set; } = [];
    public List<MerchantSiteVersion> SiteVersions { get; set; } = [];
}
