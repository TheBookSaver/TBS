namespace TBS.Web.Contracts;

/// <summary>One URL in the sitemap.</summary>
/// <param name="Id">CoreProduct id, the stable trailing segment of the URL.</param>
/// <param name="Slug">Current canonical slug.</param>
/// <param name="LastModified">
/// When the record last changed, used for the lastmod hint. Crawlers use it to
/// prioritise re-crawling, so an accurate value earns fresher indexing; a
/// blanket "now" on every URL teaches them to ignore the field entirely.
/// </param>
public sealed record SitemapEntryDto(int Id, string Slug, DateTime? LastModified);

/// <summary>
/// Shape of the sitemap set.
/// </summary>
/// <param name="TotalProducts">Indexable products.</param>
/// <param name="MaxId">
/// Highest product id. Sitemap pages are id ranges rather than offsets, so this
/// is what determines how many pages exist.
/// </param>
/// <param name="PageSize">Ids covered per sitemap page.</param>
public sealed record SitemapIndexDto(long TotalProducts, int MaxId, int PageSize);
