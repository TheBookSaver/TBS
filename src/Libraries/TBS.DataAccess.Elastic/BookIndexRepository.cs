using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.Core.Bulk;
using Elastic.Clients.Elasticsearch.Mapping;
using Microsoft.Extensions.Logging;

namespace TBS.DataAccess.Elastic;

public class BookIndexRepository(
    ElasticClientFactory factory,
    ILogger<BookIndexRepository> logger) : IBookIndexRepository
{
    private const string IndexName = "books";

    public async Task EnsureIndexAsync(CancellationToken ct = default)
    {
        var client = factory.GetClient();

        var exists = await client.Indices.ExistsAsync(IndexName, ct);
        if (exists.Exists) return;

        var create = await client.Indices.CreateAsync(IndexName, c => c
            .Settings(s => s
                .Analysis(a => a
                    // The launch markets are Ireland and the UK, so the index
                    // is analysed for English.
                    //
                    // A Turkish chain previously sat here, left over from the
                    // Idefix test feed. Applied to English titles it actively
                    // harms results: the Turkish stemmer strips suffixes that
                    // are meaningful letters in English, and the Turkish
                    // stopword list leaves "the", "of" and "and" as scoring
                    // terms.
                    //
                    // Pipeline: apostrophe stripping -> lowercase -> stopwords
                    // -> possessive stripping -> stemming -> ASCII folding, so
                    // "Tolkien's" and "Tolkiens" meet at the same term and
                    // accented names normalise.
                    //
                    // Adding a market in another language later means defining
                    // its analyzer plus a matching sub-field on Name â€” a
                    // mapping change, and therefore a reindex.
                    .Analyzers(an => an
                        .Custom("english_book", ca => ca
                            .Tokenizer("standard")
                            .CharFilter(["apostrophe_cf"])
                            .Filter(["lowercase", "english_stop_f", "english_possessive_f", "english_stemmer_f", "asciifolding"])))
                    .CharFilters(cf => cf
                        .Mapping("apostrophe_cf", mp => mp.Mappings(["'=>", "â€™=>"])))
                    .TokenFilters(tf => tf
                        .Stop("english_stop_f", st => st.Stopwords(["_english_"]))
                        .Stemmer("english_possessive_f", stm => stm.Language("possessive_english"))
                        .Stemmer("english_stemmer_f", stm => stm.Language("english")))
                )
            )
            .Mappings(m => m
                .Properties<BookDocument>(p => p
                    .IntegerNumber(f => f.Id)
                    // Analyzed for search, with a raw keyword sub-field for exact match / sorting.
                    .Text(f => f.Name, t => t
                        .Analyzer("english_book")
                        .Fields(ff => ff
                            .Keyword("raw", k => k.IgnoreAbove(256))))
                    .Keyword(f => f.Barcode)
                    .Keyword(f => f.Brand)
                    .Keyword(f => f.Category)
                    .Keyword(f => f.ProductType)

                    // Authors are both searched and faceted, so the analyzed
                    // field carries a keyword sub-field: aggregations need the
                    // exact string, while search needs the tokens.
                    .Text(f => f.Authors, t => t
                        .Analyzer("english_book")
                        .Fields(ff => ff.Keyword("raw", k => k.IgnoreAbove(256))))
                    .Keyword(f => f.Publisher)

                    // Indexed for recall but never aggregated or sorted on, so
                    // doc_values are disabled to keep the index smaller.
                    .Text(f => f.Description, t => t
                        .Analyzer("english_book")
                        .Norms(false))

                    .Keyword(f => f.Breadcrumbs)
                    .Keyword(f => f.Isbn)
                    .IntegerNumber(f => f.PublicationYear!)
                    .Keyword(f => f.Format)
                    .Keyword(f => f.Language)
                    .IntegerNumber(f => f.PageCount!)

                    // Stored for rendering only. index:false keeps it out of
                    // the inverted index â€” nobody searches by image URL.
                    .Keyword(f => f.ImageUrl, k => k.Index(false))
                    .Keyword(f => f.Slug, k => k.Index(false))

                    .Date(f => f.AddedAt!)
                    .IntegerNumber(f => f.OfferCount)
                    .Keyword(f => f.Currency)

                    // scaled_float with factor 100 stores 2-decimal currency as an integer
                    // internally â€” exact for 2dp amounts and cheaper than double.
                    .ScaledFloatNumber(f => f.MinPrice!, sf => sf.ScalingFactor(100))
                    .ScaledFloatNumber(f => f.PriceChange!, sf => sf.ScalingFactor(100))
                    .Date(f => f.PriceUpdatedAt!)
                )
            ), ct);

        if (create.IsValidResponse)
            logger.LogInformation("Elasticsearch index '{Index}' created.", IndexName);
        else
            logger.LogError("Failed to create index '{Index}': {Reason}", IndexName, create.ElasticsearchServerError?.Error?.Reason);
    }

    public async Task<int> BulkUpsertAsync(IReadOnlyList<BookDocument> documents, CancellationToken ct = default)
    {
        if (documents.Count == 0) return 0;

        var client = factory.GetClient();

        logger.LogDebug("Bulk upsert: sending {Count} documents to ES index '{Index}'.", documents.Count, IndexName);

        // IndexManyAsync is an extension on ElasticsearchClient that wraps BulkAsync.
        // ElasticClientFactory maps BookDocument.Id -> _id via DefaultMappingFor.
        var response = await client.IndexManyAsync(documents, IndexName, ct);

        logger.LogDebug("Bulk upsert: ES response received. Errors={Errors}", response.Errors);

        if (response.Errors)
        {
            var failed = response.ItemsWithErrors.Count();
            logger.LogWarning("Bulk upsert: {Failed}/{Total} documents failed.", failed, documents.Count);
            return documents.Count - failed;
        }

        return documents.Count;
    }

    public async Task<IReadOnlyDictionary<int, decimal?>> GetCurrentMinPricesAsync(
        IReadOnlyCollection<int> coreProductIds, CancellationToken ct = default)
    {
        var result = new Dictionary<int, decimal?>();
        if (coreProductIds.Count == 0) return result;

        var client = factory.GetClient();

        // Fetch by id. Callers batch these well below ES's 65,536 terms ceiling.
        var response = await client.SearchAsync<BookDocument>(s => s
            .Index(IndexName)
            .Size(coreProductIds.Count)
            .Query(q => q.Ids(i => i.Values(coreProductIds.Select(id => id.ToString()).ToArray()))),
            ct);

        if (!response.IsValidResponse)
        {
            logger.LogWarning("Failed to read current min prices: {Reason}",
                response.ElasticsearchServerError?.Error?.Reason);
            return result;
        }

        foreach (var hit in response.Documents)
            result[hit.Id] = hit.MinPrice;

        return result;
    }

    public async Task<int> BulkUpdatePricesAsync(
        IReadOnlyList<BookPriceUpdate> updates, CancellationToken ct = default)
    {
        if (updates.Count == 0) return 0;

        var client = factory.GetClient();

        logger.LogDebug("Bulk price update: sending {Count} updates to ES index '{Index}'.",
            updates.Count, IndexName);

        // Partial update: only the price fields are sent, so the metadata sync path's
        // title/brand/category values are preserved. No upsert â€” a price for a product
        // with no indexed metadata is skipped rather than creating an unsearchable
        // price-only document.
        var ops = new BulkOperationsCollection();
        foreach (var u in updates)
        {
            var partial = new BookPriceFields
            {
                MinPrice       = u.MinPrice,
                PriceChange    = u.PriceChange,
                PriceUpdatedAt = u.PriceUpdatedAt,
            };

            ops.Add(new BulkUpdateOperation<BookDocument, BookPriceFields>(
                new Id(u.CoreProductId.ToString()))
            {
                Doc = partial,
            });
        }

        var response = await client.BulkAsync(new BulkRequest(IndexName) { Operations = ops }, ct);

        if (!response.IsValidResponse)
        {
            logger.LogWarning("Bulk price update failed: {Reason}",
                response.ElasticsearchServerError?.Error?.Reason);
            return 0;
        }

        if (response.Errors)
        {
            // document_missing_exception is expected and benign: the price path can run
            // before the metadata path has indexed a newly correlated product. It will be
            // picked up on a later cycle once the document exists.
            var failedItems = response.ItemsWithErrors.ToList();
            var missing     = failedItems.Count(i => i.Error?.Type == "document_missing_exception");
            var realErrors  = failedItems.Count - missing;

            if (missing > 0)
                logger.LogDebug("Bulk price update: {Missing} products not yet indexed; will retry next cycle.", missing);

            if (realErrors > 0)
                logger.LogWarning("Bulk price update: {Failed}/{Total} updates failed.", realErrors, updates.Count);

            return updates.Count - failedItems.Count;
        }

        return updates.Count;
    }

    /// <summary>
    /// The price-only subset sent in a partial update. Property names must match the
    /// serialized field names on <see cref="BookDocument"/>.
    /// </summary>
    private sealed class BookPriceFields
    {
        public decimal   MinPrice       { get; set; }
        public decimal?  PriceChange    { get; set; }
        public DateTime  PriceUpdatedAt { get; set; }
    }
}


