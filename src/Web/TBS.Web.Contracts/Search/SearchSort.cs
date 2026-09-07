using System.Text.Json.Serialization;

namespace TBS.Web.Contracts.Search;

/// <summary>
/// Sort orders offered on the results page.
///
/// Serialised by name, not by number: these values appear in URLs
/// (?sort=price_asc) which are indexed by search engines and bookmarked by
/// users. Renumbering an enum would silently change the meaning of existing
/// links, so the wire format is the string.
///
/// The converter is declared on the type rather than left to a global
/// serializer setting. Global options are not consistently picked up by
/// OpenAPI schema generation, so the document described this as an integer
/// while the intent was a string — and the generated TypeScript client
/// inherited that mistake. Attaching it here makes the type carry its own
/// contract wherever it is used.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<SearchSort>))]
public enum SearchSort
{
    /// <summary>Elasticsearch relevance. The default for a keyword query.</summary>
    Relevance = 0,

    PriceAsc = 1,
    PriceDesc = 2,

    /// <summary>Most recently added to the catalogue.</summary>
    Newest = 3,

    /// <summary>
    /// Largest recent drop, using BookDocument.PriceChange. Note that this is
    /// measured against the previous indexed value, not a fixed window, so it
    /// supports a "price dropped" ranking but cannot justify a "cheapest in 30
    /// days" claim.
    /// </summary>
    BiggestDrop = 4,
}
