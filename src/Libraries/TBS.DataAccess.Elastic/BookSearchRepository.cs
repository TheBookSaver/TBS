using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.Aggregations;
using Elastic.Clients.Elasticsearch.Core.Search;
using Elastic.Clients.Elasticsearch.QueryDsl;
using Microsoft.Extensions.Logging;

namespace TBS.DataAccess.Elastic;

/// <inheritdoc cref="IBookSearchRepository"/>
public class BookSearchRepository(
    ElasticClientFactory factory,
    ILogger<BookSearchRepository> logger) : IBookSearchRepository
{
    private const string IndexName = "books";

    public async Task<BookSearchResult> SearchAsync(BookSearchQuery query, CancellationToken ct = default)
    {
        var client = factory.GetClient();

        var must = BuildTextQuery(query.Text);
        var filters = BuildFilters(query);

        var response = await client.SearchAsync<BookDocument>(s =>
        {
            s.Index(IndexName)
             .From(Math.Max(0, query.From))
             .Size(Math.Max(1, query.Size))
             // The default caps the reported total at 10,000. Pagination needs
             // a real figure to compute the last page, and understating the
             // result count also weakens the "N results" copy on the page.
             .TrackTotalHits(new TrackHits(true))
             .Query(q => q.Bool(b =>
             {
                 if (must is not null) b.Must([must]);
                 // Filter context, not must: these clauses do not contribute to
                 // scoring and are served from the filter cache, which is what
                 // keeps repeated facet navigation cheap.
                 if (filters.Count > 0) b.Filter(filters.ToArray());
             }));

            ApplySort(s, query.Sort, hasText: query.Text is not null);

            if (query.IncludeFacets)
                ApplyAggregations(s);
        }, ct);

        if (!response.IsValidResponse)
        {
            logger.LogError("Book search failed: {Reason}",
                response.ElasticsearchServerError?.Error?.Reason);

            return new BookSearchResult([], 0, []);
        }

        return new BookSearchResult(
            response.Documents.ToList(),
            response.Total,
            query.IncludeFacets ? ReadFacets(response) : []);
    }

    public async Task<BookDocument?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var client = factory.GetClient();

        var response = await client.GetAsync<BookDocument>(id, g => g.Index(IndexName), ct);

        if (response.IsValidResponse && response.Found)
            return response.Source;

        return null;
    }

    public async Task<IReadOnlyList<BookDocument>> SuggestAsync(
        string prefix, int size = 8, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(prefix)) return [];

        var client = factory.GetClient();

        var response = await client.SearchAsync<BookDocument>(s => s
            .Index(IndexName)
            .Size(size)
            .Query(q => q
                // match_bool_prefix treats the final token as a prefix and the
                // rest as whole terms, which is what as-you-type actually needs:
                // "lord of the ri" should match before the user finishes "rings".
                .MatchBoolPrefix(m => m
                    .Field(f => f.Name)
                    .Query(prefix))),
            ct);

        if (!response.IsValidResponse)
        {
            logger.LogWarning("Suggest failed: {Reason}",
                response.ElasticsearchServerError?.Error?.Reason);
            return [];
        }

        return response.Documents.ToList();
    }

    public async Task<IReadOnlyList<BookDocument>> ListByIdRangeAsync(
        int fromId, int toId, int size, CancellationToken ct = default)
    {
        var client = factory.GetClient();

        var response = await client.SearchAsync<BookDocument>(s => s
            .Index(IndexName)
            .Size(size)
            // Sorted by id so a page is reproducible: regenerating the same
            // sitemap page must produce the same URLs in the same order, or
            // crawlers see churn that is not really there.
            .Sort(so => so.Field(f => f.Id, fs => fs.Order(SortOrder.Asc)))
            .Query(new NumberRangeQuery(Infer.Field<BookDocument>(f => f.Id))
            {
                Gte = fromId,
                Lt = toId,
            }),
            ct);

        if (!response.IsValidResponse)
        {
            logger.LogError("Sitemap range query failed: {Reason}",
                response.ElasticsearchServerError?.Error?.Reason);
            return [];
        }

        return response.Documents.ToList();
    }

    public async Task<(long Total, int MaxId)> GetCatalogueBoundsAsync(CancellationToken ct = default)
    {
        var client = factory.GetClient();

        // Size 1 sorted by id descending: the highest id and the total arrive
        // in one round trip without materialising the catalogue.
        var response = await client.SearchAsync<BookDocument>(s => s
            .Index(IndexName)
            .Size(1)
            .TrackTotalHits(new TrackHits(true))
            .Sort(so => so.Field(f => f.Id, fs => fs.Order(SortOrder.Desc))),
            ct);

        if (!response.IsValidResponse)
        {
            logger.LogError("Catalogue bounds query failed: {Reason}",
                response.ElasticsearchServerError?.Error?.Reason);
            return (0, 0);
        }

        var maxId = response.Documents.FirstOrDefault()?.Id ?? 0;
        return (response.Total, maxId);
    }

    /// <summary>
    /// Builds the scoring part of the query.
    ///
    /// Field weights encode how much each signal is worth: a title match is the
    /// strongest evidence, authors next, and descriptions are merchant-supplied
    /// and often keyword-stuffed, so they are left at parity to avoid promoting
    /// poor matches. ISBN and barcode are matched exactly and boosted hard,
    /// because a user pasting an identifier wants that exact book and nothing
    /// else.
    /// </summary>
    private static Query? BuildTextQuery(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        var trimmed = text.Trim();

        return new BoolQuery
        {
            Should =
            [
                new MultiMatchQuery
                {
                    Query = trimmed,
                    Fields = Fields.FromStrings(["name^5", "authors^3", "description"]),
                    // best_fields: a strong match in one field beats weak
                    // matches spread across several, which suits distinct
                    // fields like title vs description.
                    Type = TextQueryType.BestFields,
                    // Tolerates one typo on longer terms while keeping short
                    // words exact, where edit distance produces noise.
                    Fuzziness = new Fuzziness("AUTO"),
                },
                new TermQuery(Infer.Field<BookDocument>(f => f.Isbn)) { Value = trimmed, Boost = 20 },
                new TermQuery(Infer.Field<BookDocument>(f => f.Barcode)) { Value = trimmed, Boost = 20 },
            ],
            MinimumShouldMatch = 1,
        };
    }

    private static List<Query> BuildFilters(BookSearchQuery query)
    {
        var filters = new List<Query>();

        if (!string.IsNullOrWhiteSpace(query.Category))
            filters.Add(new TermQuery(Infer.Field<BookDocument>(f => f.Category)) { Value = query.Category });

        if (!string.IsNullOrWhiteSpace(query.Author))
            filters.Add(new TermQuery(Infer.Field<BookDocument>(f => f.Authors.Suffix("raw"))) { Value = query.Author });

        if (!string.IsNullOrWhiteSpace(query.Publisher))
            filters.Add(new TermQuery(Infer.Field<BookDocument>(f => f.Publisher)) { Value = query.Publisher });

        if (!string.IsNullOrWhiteSpace(query.Format))
            filters.Add(new TermQuery(Infer.Field<BookDocument>(f => f.Format)) { Value = query.Format });

        if (!string.IsNullOrWhiteSpace(query.Language))
            filters.Add(new TermQuery(Infer.Field<BookDocument>(f => f.Language)) { Value = query.Language });

        if (query.MinPrice is not null || query.MaxPrice is not null)
        {
            // Bounds apply to the cheapest offer, so "under Â£10" means the book
            // can actually be had for under Â£10 â€” not that some merchant
            // happens to list it that low among dearer ones.
            filters.Add(new NumberRangeQuery(Infer.Field<BookDocument>(f => f.MinPrice!))
            {
                Gte = query.MinPrice is null ? null : (double)query.MinPrice.Value,
                Lte = query.MaxPrice is null ? null : (double)query.MaxPrice.Value,
            });
        }

        return filters;
    }

    private static void ApplySort(
        SearchRequestDescriptor<BookDocument> s, BookSearchSort sort, bool hasText)
    {
        switch (sort)
        {
            case BookSearchSort.PriceAsc:
                // Books with no priced offer sort last in both directions: an
                // unpriced book is never the most useful answer to a
                // price-ordered query, and letting nulls lead would fill the
                // first page with items the user cannot buy.
                s.Sort(so => so.Field(f => f.MinPrice!, fs => fs
                    .Order(SortOrder.Asc)
                    .Missing("_last")));
                break;

            case BookSearchSort.PriceDesc:
                s.Sort(so => so.Field(f => f.MinPrice!, fs => fs
                    .Order(SortOrder.Desc)
                    .Missing("_last")));
                break;

            case BookSearchSort.Newest:
                s.Sort(so => so.Field(f => f.AddedAt!, fs => fs
                    .Order(SortOrder.Desc)
                    .Missing("_last")));
                break;

            case BookSearchSort.BiggestDrop:
                // PriceChange is signed and negative means a drop, so ascending
                // puts the largest falls first.
                s.Sort(so => so.Field(f => f.PriceChange!, fs => fs
                    .Order(SortOrder.Asc)
                    .Missing("_last")));
                break;

            case BookSearchSort.Relevance:
            default:
                // With no query text every document scores identically, so
                // _score would leave the order down to internal segment layout
                // and shuffle between requests â€” including between page 1 and
                // page 2, which duplicates and drops results. Browse falls back
                // to a stable, meaningful order instead.
                if (hasText)
                    s.Sort(so => so.Score(sc => sc.Order(SortOrder.Desc)));
                else
                    s.Sort(so => so.Field(f => f.OfferCount, fs => fs.Order(SortOrder.Desc)));
                break;
        }
    }

    private static void ApplyAggregations(SearchRequestDescriptor<BookDocument> s)
    {
        // Facet counts are computed over the entire result set, which is
        // precisely why they cannot be derived client-side from one page of
        // hits: page 1 of 5,000 matches knows nothing about the other 4,976.
        s.Aggregations(aggs => aggs
            .Add(BookFacetKeys.Category, a => a
                .Terms(t => t.Field(f => f.Category).Size(30)))
            .Add(BookFacetKeys.Author, a => a
                .Terms(t => t.Field(f => f.Authors.Suffix("raw")).Size(30)))
            .Add(BookFacetKeys.Publisher, a => a
                .Terms(t => t.Field(f => f.Publisher).Size(30)))
            .Add(BookFacetKeys.Format, a => a
                .Terms(t => t.Field(f => f.Format).Size(10))));
    }

    private static List<BookFacet> ReadFacets(SearchResponse<BookDocument> response)
    {
        var facets = new List<BookFacet>();

        foreach (var key in new[]
        {
            BookFacetKeys.Category,
            BookFacetKeys.Author,
            BookFacetKeys.Publisher,
            BookFacetKeys.Format,
        })
        {
            var buckets = new List<BookFacetBucket>();

            if (response.Aggregations?.TryGetValue(key, out var agg) == true
                && agg is StringTermsAggregate terms)
            {
                foreach (var bucket in terms.Buckets)
                {
                    var value = bucket.Key.ToString();
                    // Empty-string buckets come from documents where the field
                    // was never populated. Offering "" as a filter would look
                    // like a bug to the user and would produce an empty page.
                    if (!string.IsNullOrWhiteSpace(value))
                        buckets.Add(new BookFacetBucket(value, bucket.DocCount));
                }
            }

            facets.Add(new BookFacet(key, buckets));
        }

        return facets;
    }
}
