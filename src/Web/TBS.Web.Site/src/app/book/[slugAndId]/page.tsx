import type { Metadata } from "next";
import { notFound, permanentRedirect } from "next/navigation";
import Link from "next/link";
import { apiFetchOrNull } from "@/lib/api/client";
import type { ProductDetailResponse } from "@/lib/api/types";
import { parseProductPath, productPath } from "@/lib/product-url";
import { BookCover } from "@/components/BookCover";
import { OfferTable } from "@/components/OfferTable";
import { JsonLd } from "@/components/JsonLd";

type PageProps = {
  params: Promise<{ slugAndId: string }>;
};

const SITE_URL = process.env.NEXT_PUBLIC_SITE_URL ?? "http://localhost:3000";

/**
 * Fetches a product.
 *
 * No cookies are forwarded and no region is passed, so every visitor and every
 * crawler gets the same cacheable response. Region-specific shipping
 * eligibility is applied client-side from the region cookie instead — baking
 * it into the cached HTML would either fragment the cache per country or, far
 * worse, serve one visitor's region view to another.
 *
 * This is also what guarantees the crawler sees the complete offer list.
 */
async function fetchProduct(id: number): Promise<ProductDetailResponse | null> {
  return apiFetchOrNull<ProductDetailResponse>(`/api/products/${id}`, {
    // Prices move, but not by the second. Ten minutes keeps pages fresh while
    // collapsing repeated crawling of the same book into one upstream query.
    revalidate: 600,
    tags: [`product-${id}`],
  });
}

export async function generateMetadata({ params }: PageProps): Promise<Metadata> {
  const { slugAndId } = await params;
  const parsed = parseProductPath(slugAndId);

  if (!parsed) return { title: "Not found | The Book Saver" };

  const product = await fetchProduct(parsed.id);
  if (!product) return { title: "Not found | The Book Saver" };

  const canonical = `${SITE_URL}${product.canonicalPath}`;

  const description =
    product.description?.slice(0, 155) ??
    `Compare prices for ${product.title}${product.author ? ` by ${product.author}` : ""} across merchants in Ireland and the UK.`;

  return {
    title: `${product.title}${product.author ? ` by ${product.author}` : ""} | The Book Saver`,
    description,
    // Always the id-derived canonical, never the requested URL. A stale or
    // hand-edited slug must consolidate onto one address rather than creating
    // a second indexable copy of the same book.
    alternates: { canonical },
    openGraph: {
      type: "website",
      title: product.title,
      description,
      url: canonical,
      images: product.imageUrl ? [{ url: product.imageUrl }] : undefined,
    },
    robots: { index: true, follow: true },
  };
}

export default async function ProductPage({ params }: PageProps) {
  const { slugAndId } = await params;
  const parsed = parseProductPath(slugAndId);

  if (!parsed) notFound();

  const product = await fetchProduct(parsed.id);
  if (!product) notFound();

  // The slug is cosmetic, so a mismatch is not an error — it is an old or
  // hand-edited link. A permanent redirect consolidates it onto the canonical
  // URL and transfers ranking, where a 404 would discard it.
  if (parsed.slug !== product.slug) {
    permanentRedirect(productPath(product.slug, product.id));
  }

  const canonical = `${SITE_URL}${product.canonicalPath}`;

  return (
    <div className="mx-auto max-w-5xl px-4 py-8 sm:px-6 lg:px-8">
      <JsonLd data={buildProductJsonLd(product, canonical)} />
      <JsonLd data={buildBreadcrumbJsonLd(product, canonical)} />

      <nav aria-label="Breadcrumb" className="mb-6 text-sm text-slate-500">
        <ol className="flex flex-wrap items-center gap-1">
          <li><Link href="/" className="hover:underline">Home</Link></li>
          <li aria-hidden="true">/</li>
          <li><Link href="/search" className="hover:underline">Books</Link></li>
          {product.category && (
            <>
              <li aria-hidden="true">/</li>
              <li>
                <Link
                  href={`/search?category=${encodeURIComponent(product.category)}`}
                  className="hover:underline"
                >
                  {product.category}
                </Link>
              </li>
            </>
          )}
        </ol>
      </nav>

      <div className="flex flex-col gap-8 sm:flex-row">
        <div className="w-full max-w-[220px] shrink-0 self-start">
          {/* The largest above-the-fold image, so it drives LCP. */}
          <BookCover
            src={product.imageUrl}
            title={product.title}
            priority
            sizes="220px"
          />
        </div>

        <div className="min-w-0 flex-1">
          <h1 className="text-2xl font-semibold text-slate-900">
            {product.title}
          </h1>

          {product.author && (
            <p className="mt-1 text-slate-600">
              by{" "}
              <Link
                href={`/search?author=${encodeURIComponent(product.author)}`}
                className="hover:underline"
              >
                {product.author}
              </Link>
            </p>
          )}

          <dl className="mt-4 grid grid-cols-[auto_1fr] gap-x-4 gap-y-1 text-sm">
            {product.publisher && (
              <>
                <dt className="text-slate-500">Publisher</dt>
                <dd className="text-slate-900">{product.publisher}</dd>
              </>
            )}
            {product.isbn && (
              <>
                <dt className="text-slate-500">ISBN</dt>
                <dd className="font-mono text-slate-900">{product.isbn}</dd>
              </>
            )}
          </dl>

          {product.description && (
            <p className="mt-4 text-sm leading-relaxed text-slate-700">
              {product.description}
            </p>
          )}
        </div>
      </div>

      <section className="mt-10">
        <h2 className="mb-3 text-lg font-semibold text-slate-900">
          {product.offers.length > 0
            ? `Compare ${product.offers.length} ${product.offers.length === 1 ? "offer" : "offers"}`
            : "Offers"}
        </h2>

        <OfferTable offers={product.offers} />

        <p className="mt-3 text-xs text-slate-500">
          {/*
            Affiliate disclosure. Required by the UK CAP Code and the EU
            Unfair Commercial Practices Directive, and it must be visible
            before the user clicks out, not buried in a footer policy page.
          */}
          The Book Saver may earn a commission when you buy through these links. This
          never affects the price you pay or how offers are ordered.
        </p>
      </section>
    </div>
  );
}

/**
 * Product structured data.
 *
 * Earns price and availability rich results, which materially lift
 * click-through from the search page — the cheapest traffic gain available to
 * a site with no advertising budget.
 */
function buildProductJsonLd(
  product: ProductDetailResponse,
  canonical: string,
): Record<string, unknown> {
  const data: Record<string, unknown> = {
    "@context": "https://schema.org",
    "@type": "Book",
    name: product.title,
    url: canonical,
  };

  if (product.author) data.author = { "@type": "Person", name: product.author };
  if (product.publisher) data.publisher = { "@type": "Organization", name: product.publisher };
  if (product.description) data.description = product.description;
  if (product.imageUrl) data.image = product.imageUrl;
  // gtin13 rather than the deprecated isbn property, and only when present:
  // asserting an empty identifier is worse than omitting the field.
  if (product.isbn) data.gtin13 = product.isbn;

  if (product.aggregate) {
    data.offers = {
      "@type": "AggregateOffer",
      lowPrice: product.aggregate.lowPrice,
      highPrice: product.aggregate.highPrice,
      // Single currency, supplied by the API, which excludes rather than
      // converts offers in other currencies. Converting would assert a price
      // that cannot actually be paid — a misrepresentation in machine-readable
      // form, and grounds for losing rich-result eligibility.
      priceCurrency: product.aggregate.priceCurrency,
      offerCount: product.aggregate.offerCount,
      availability: "https://schema.org/InStock",
    };
  }

  return data;
}

/**
 * Breadcrumb structured data, which Google renders in place of the raw URL in
 * results — more readable, and it surfaces the category as an extra keyword.
 */
function buildBreadcrumbJsonLd(
  product: ProductDetailResponse,
  canonical: string,
): Record<string, unknown> {
  const items: Record<string, unknown>[] = [
    { "@type": "ListItem", position: 1, name: "Home", item: SITE_URL },
    { "@type": "ListItem", position: 2, name: "Books", item: `${SITE_URL}/search` },
  ];

  if (product.category) {
    items.push({
      "@type": "ListItem",
      position: 3,
      name: product.category,
      item: `${SITE_URL}/search?category=${encodeURIComponent(product.category)}`,
    });
  }

  items.push({
    "@type": "ListItem",
    position: items.length + 1,
    name: product.title,
    item: canonical,
  });

  return {
    "@context": "https://schema.org",
    "@type": "BreadcrumbList",
    itemListElement: items,
  };
}
