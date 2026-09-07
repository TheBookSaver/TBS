using TBS.DataAccess.ClickHouse;
using TBS.DataAccess.Elastic;
using TBS.Web.Api.Services;
using TBS.Web.Contracts;
using TBS.Web.Contracts.Products;
using Microsoft.AspNetCore.Mvc;

namespace TBS.Web.Api.Controllers;

/// <summary>Public product detail.</summary>
[ApiController]
[Route("api/products")]
public class ProductsController(
    IBookSearchRepository books,
    IProductOfferRepository offers,
    MerchantDirectory merchantDirectory,
    ILogger<ProductsController> logger) : ControllerBase
{
    /// <summary>
    /// A single book with its live offers.
    ///
    /// Looked up by id alone. The slug in the public URL is decorative and is
    /// never used to resolve the record, which is what lets a corrected title
    /// change the URL without turning the old one into a 404. The canonical
    /// path is returned so the caller can redirect a stale slug.
    ///
    /// Deliberately takes no region parameter: the response is identical for
    /// every visitor and every crawler, and therefore cacheable. Shipping
    /// eligibility is evaluated in the browser from the returned country lists.
    /// </summary>
    /// <param name="id">CoreProduct id.</param>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProductDetailResponse>> GetById(
        int id, CancellationToken ct)
    {
        var doc = await books.GetByIdAsync(id, ct);
        if (doc is null) return NotFound();

        // Offers and merchant metadata are independent, so they are fetched
        // concurrently rather than serially — this is the slowest part of the
        // page and it is on the critical path for Largest Contentful Paint.
        var offersTask = offers.GetOffersAsync(id, ct);
        var merchantsTask = merchantDirectory.GetAllAsync(ct);

        await Task.WhenAll(offersTask, merchantsTask);

        var productOffers = await offersTask;
        var merchants = await merchantsTask;

        var slug = string.IsNullOrWhiteSpace(doc.Slug)
            ? SlugGenerator.Create(doc.Name)
            : doc.Slug;

        var offerDtos = new List<OfferDto>(productOffers.Count);

        foreach (var offer in productOffers)
        {
            // An offer from a merchant that has been deactivated or deleted is
            // skipped rather than shown nameless: an unattributed price on a
            // comparison site is not actionable.
            //
            // Logged, not silent. Dropping every offer without a trace looks
            // identical to "this book has no offers", which is indistinguishable
            // from a data problem and extremely hard to diagnose from the
            // outside.
            if (!merchants.TryGetValue(offer.MerchantId, out var merchant))
            {
                logger.LogWarning(
                    "Offer for product {ProductId} references merchant {MerchantId}, which is not "
                    + "published; offer hidden.", id, offer.MerchantId);
                continue;
            }

            // No currency means the feed never stated one. Showing the number
            // anyway would invent a currency; skipping keeps the page honest.
            if (string.IsNullOrWhiteSpace(offer.Currency))
            {
                logger.LogWarning(
                    "Offer for product {ProductId} from merchant {MerchantId} has no currency; skipped.",
                    id, offer.MerchantId);
                continue;
            }

            offerDtos.Add(new OfferDto(
                MerchantId: merchant.Id,
                MerchantName: merchant.Name,
                MerchantLogoUrl: merchant.LogoUrl,
                // Conversion is not wired up yet, so the Approx* fields stay
                // null and the UI shows only the payable amount.
                Price: new PriceDto(offer.Price, offer.Currency),
                Availability: null,
                Condition: null,
                ShipsToCountries: merchant.Countries,
                OutPath: $"/out/{id}/{merchant.Id}"));
        }

        var response = new ProductDetailResponse(
            Id: doc.Id,
            Slug: slug,
            CanonicalPath: SlugGenerator.ProductPath(slug, doc.Id),
            Title: doc.Name,
            Author: doc.Authors.Count > 0 ? doc.Authors[0] : string.Empty,
            Publisher: string.IsNullOrWhiteSpace(doc.Publisher) ? null : doc.Publisher,
            Isbn: string.IsNullOrWhiteSpace(doc.Isbn) ? null : doc.Isbn,
            Description: string.IsNullOrWhiteSpace(doc.Description) ? null : doc.Description,
            ImageUrl: string.IsNullOrWhiteSpace(doc.ImageUrl) ? null : doc.ImageUrl,
            Category: string.IsNullOrWhiteSpace(doc.Category) ? null : doc.Category,
            Offers: offerDtos,
            Aggregate: BuildAggregate(offerDtos),
            // Wishlist state is resolved once the wishlist endpoints exist.
            InWishlist: false);

        return Ok(response);
    }

    /// <summary>
    /// Builds the AggregateOffer for structured data.
    ///
    /// Schema.org allows a single currency per aggregate, and converting to
    /// force everything into one would assert a price the user cannot actually
    /// pay — a misrepresentation in machine-readable form, which is exactly
    /// what costs rich-result eligibility. Offers in other currencies are
    /// therefore excluded from the aggregate while still being displayed on the
    /// page.
    ///
    /// The currency with the most offers wins, since that is the one most
    /// visitors will transact in.
    /// </summary>
    private static AggregateOfferDto? BuildAggregate(IReadOnlyList<OfferDto> offers)
    {
        if (offers.Count == 0) return null;

        var dominant = offers
            .GroupBy(o => o.Price.Currency, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .First();

        var amounts = dominant.Select(o => o.Price.Amount).ToList();

        return new AggregateOfferDto(
            LowPrice: amounts.Min(),
            HighPrice: amounts.Max(),
            PriceCurrency: dominant.Key,
            OfferCount: amounts.Count);
    }
}
