using TBS.DataAccess.Elastic;
using TBS.Web.Contracts;
using TBS.Web.Contracts.Search;

namespace TBS.Web.Api.Services;

/// <summary>
/// Translates between the web contract and the Elasticsearch query model, and
/// owns the indexation policy for results pages.
///
/// Faceted navigation is the most common way a price comparison site destroys
/// its own SEO: filter combinations generate effectively unlimited URLs, and a
/// crawler spends its budget on ?publisher=x&amp;format=y&amp;page=41 instead of the
/// pages that can actually rank. The rules below are therefore centralised here
/// rather than being decided in the frontend, where they would drift.
/// </summary>
public static class SearchMapper
{
    /// <summary>
    /// Facets whose filtered pages are worth indexing.
    ///
    /// Only category and author. Both have genuine external search demand
    /// ("science fiction books", "tolkien books") and a bounded number of
    /// values. Publisher, format, language and price ranges are useful filters
    /// but nobody searches for them as landing pages, so indexing them would
    /// spend crawl budget without any prospect of return.
    /// </summary>
    private static readonly HashSet<string> IndexableFacets =
        new(StringComparer.OrdinalIgnoreCase) { BookFacetKeys.Category, BookFacetKeys.Author };

    /// <summary>
    /// Deepest page still worth indexing. Beyond this the content is thin and
    /// near-duplicated, and crawling it displaces genuinely useful pages.
    /// </summary>
    private const int MaxIndexablePage = 5;

    public static BookSearchQuery ToQuery(SearchRequest request) => new()
    {
        Text = request.Q,
        Category = request.Category,
        Author = request.Author,
        Publisher = request.Publisher,
        MinPrice = request.MinPrice,
        MaxPrice = request.MaxPrice,
        Sort = request.Sort switch
        {
            SearchSort.PriceAsc => BookSearchSort.PriceAsc,
            SearchSort.PriceDesc => BookSearchSort.PriceDesc,
            SearchSort.Newest => BookSearchSort.Newest,
            SearchSort.BiggestDrop => BookSearchSort.BiggestDrop,
            _ => BookSearchSort.Relevance,
        },
        From = (request.Page - 1) * request.PageSize,
        Size = request.PageSize,
        IncludeFacets = true,
    };

    public static SearchResponse ToResponse(
        SearchRequest request,
        BookSearchResult result,
        Func<BookDocument, PriceDto?> priceFactory)
    {
        var items = result.Hits.Select(doc => new SearchResultItem(
            Id: doc.Id,
            Slug: string.IsNullOrWhiteSpace(doc.Slug) ? SlugGenerator.Create(doc.Name) : doc.Slug,
            Title: doc.Name,
            Author: doc.Authors.Count > 0 ? doc.Authors[0] : string.Empty,
            ImageUrl: string.IsNullOrWhiteSpace(doc.ImageUrl) ? null : doc.ImageUrl,
            FromPrice: priceFactory(doc),
            // Negative means the last indexed change was a fall.
            PriceDropped: doc.PriceChange < 0,
            OfferCount: doc.OfferCount)).ToList();

        var totalPages = result.Total == 0
            ? 0
            : (int)Math.Min(
                Math.Ceiling(result.Total / (double)request.PageSize),
                SearchRequest.MaxPage);

        var facets = BuildFacets(request, result);

        return new SearchResponse(
            Items: items,
            Facets: facets,
            Page: new PageInfo(request.Page, request.PageSize, result.Total, totalPages),
            Sort: request.Sort,
            Indexable: IsIndexable(request, result),
            CanonicalPath: BuildCanonicalPath(request));
    }

    /// <summary>
    /// Whether this exact results page should be indexed.
    ///
    /// Deliberately conservative — the cost of wrongly indexing is a diluted,
    /// budget-wasting index, while the cost of wrongly excluding is one missing
    /// page.
    /// </summary>
    private static bool IsIndexable(SearchRequest request, BookSearchResult result)
    {
        // An empty page has nothing to rank for and, indexed at scale, reads as
        // a low-quality site.
        if (result.Total == 0) return false;

        // Internal site-search results. Google's own guidance is to keep these
        // out of the index: they are user-generated URLs of unbounded variety
        // and near-zero individual value.
        if (!string.IsNullOrWhiteSpace(request.Q)) return false;

        // Non-indexable filters are present, so this is a refinement of a
        // canonical page rather than a landing page in its own right.
        if (!string.IsNullOrWhiteSpace(request.Publisher)) return false;
        if (request.MinPrice is not null || request.MaxPrice is not null) return false;

        // A non-default sort produces the same set in a different order —
        // textbook duplicate content.
        if (request.Sort != SearchSort.Relevance) return false;

        if (request.Page > MaxIndexablePage) return false;

        // Stacking two indexable facets still multiplies out combinatorially,
        // so only one refinement at a time is treated as a landing page.
        var indexableFilters = 0;
        if (!string.IsNullOrWhiteSpace(request.Category)) indexableFilters++;
        if (!string.IsNullOrWhiteSpace(request.Author)) indexableFilters++;

        return indexableFilters <= 1;
    }

    /// <summary>
    /// Canonical URL for the page: the same view stripped of parameters that do
    /// not define a distinct, indexable page. Sorted and price-filtered variants
    /// therefore consolidate onto one URL rather than competing with it.
    /// </summary>
    private static string BuildCanonicalPath(SearchRequest request)
    {
        var query = new List<string>();

        if (!string.IsNullOrWhiteSpace(request.Category))
            query.Add($"category={Uri.EscapeDataString(request.Category)}");

        if (!string.IsNullOrWhiteSpace(request.Author))
            query.Add($"author={Uri.EscapeDataString(request.Author)}");

        // Page is kept: page 2 is genuinely different content from page 1, and
        // canonicalising it to page 1 hides the rest of the catalogue from
        // crawlers entirely.
        if (request.Page > 1)
            query.Add($"page={request.Page}");

        return query.Count == 0 ? "/search" : $"/search?{string.Join("&", query)}";
    }

    private static List<FacetGroup> BuildFacets(SearchRequest request, BookSearchResult result)
    {
        var groups = new List<FacetGroup>();

        foreach (var facet in result.Facets)
        {
            var selected = facet.Key switch
            {
                BookFacetKeys.Category => request.Category,
                BookFacetKeys.Author => request.Author,
                BookFacetKeys.Publisher => request.Publisher,
                _ => null,
            };

            var values = facet.Buckets
                .Select(b => new FacetValue(
                    Value: b.Value,
                    Label: b.Value,
                    Count: b.Count,
                    Selected: string.Equals(b.Value, selected, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            groups.Add(new FacetGroup(
                Key: facet.Key,
                Label: Humanize(facet.Key),
                Indexable: IndexableFacets.Contains(facet.Key),
                Values: values));
        }

        return groups;
    }

    private static string Humanize(string key) => key switch
    {
        BookFacetKeys.Category => "Category",
        BookFacetKeys.Author => "Author",
        BookFacetKeys.Publisher => "Publisher",
        BookFacetKeys.Format => "Format",
        _ => key,
    };
}
