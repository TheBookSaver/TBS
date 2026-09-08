import type { Metadata } from "next";
import { apiFetch } from "@/lib/api/client";
import type { SearchResponse } from "@/lib/api/types";
import { buildSearchUrl, parseSearchParams } from "@/lib/search-url";
import { formatCount } from "@/lib/format";
import { BookCard } from "@/components/BookCard";
import { FacetPanel } from "@/components/FacetPanel";
import { SortLinks } from "@/components/SortLinks";
import { Pagination } from "@/components/Pagination";

type PageProps = {
  searchParams: Promise<Record<string, string | string[] | undefined>>;
};

/**
 * Fetches a results page.
 *
 * No cookies are forwarded, so the response is identical for every visitor and
 * can be cached and shared. Results pages carry no personal data: prices come
 * from the Elasticsearch metadata rather than live per-region offers, which is
 * exactly what makes them cacheable.
 *
 * A short revalidate window keeps prices reasonably fresh while collapsing the
 * repeated crawling of category pages into one upstream query.
 */
async function fetchResults(
  search: string,
): Promise<SearchResponse> {
  return apiFetch<SearchResponse>(`/api/search${search}`, {
    revalidate: 300,
    tags: ["search"],
  });
}

export async function generateMetadata({
  searchParams,
}: PageProps): Promise<Metadata> {
  const params = parseSearchParams(await searchParams);

  const title = params.q
    ? `Search: ${params.q}`
    : params.author
      ? `Books by ${params.author}`
      : params.category
        ? `${params.category} books`
        : "Browse books";

  // The API decides indexability and the canonical URL; the page only reports
  // them. Duplicating that logic here is how the meta tags and the crawl
  // policy drift apart.
  let indexable = false;
  let canonical = buildSearchUrl(params);

  try {
    const qs = new URLSearchParams();
    Object.entries(params).forEach(([k, v]) => {
      if (v !== undefined) qs.set(k, String(v));
    });

    const data = await fetchResults(qs.toString() ? `?${qs}` : "");
    indexable = data.indexable;
    canonical = data.canonicalPath;
  } catch {
    // If the API is unreachable, stay noindex. Letting a broken or empty page
    // into the index is far more costly than briefly omitting a good one.
  }

  return {
    title: `${title} | The Book Saver`,
    description:
      "Compare book prices across merchants in Ireland and the UK. Find the cheapest offer and track price drops.",
    alternates: { canonical },
    robots: indexable
      ? { index: true, follow: true }
      : // follow is kept even when noindex: the page should not rank, but the
        // links out of it to individual books still deserve to be discovered.
        { index: false, follow: true },
  };
}

export default async function SearchPage({ searchParams }: PageProps) {
  const raw = await searchParams;
  const params = parseSearchParams(raw);

  const qs = new URLSearchParams();
  Object.entries(params).forEach(([k, v]) => {
    if (v !== undefined) qs.set(k, String(v));
  });

  const data = await fetchResults(qs.toString() ? `?${qs}` : "");

  const heading = params.q
    ? `Results for “${params.q}”`
    : params.author
      ? `Books by ${params.author}`
      : params.category
        ? `${params.category}`
        : "Browse books";

  return (
    <div className="mx-auto max-w-7xl px-4 py-6 sm:px-6 lg:px-8">
      <header className="mb-6">
        <h1 className="text-2xl font-semibold text-slate-900">{heading}</h1>
        <p className="mt-1 text-sm text-slate-500">
          {formatCount(data.page.totalResults)}{" "}
          {data.page.totalResults === 1 ? "book" : "books"}
        </p>
      </header>

      <div className="flex flex-col gap-8 lg:flex-row">
        <div className="lg:w-56 lg:shrink-0">
          <FacetPanel facets={data.facets} params={params} />
        </div>

        <div className="min-w-0 flex-1">
          <div className="mb-4">
            <SortLinks params={params} />
          </div>

          {data.items.length === 0 ? (
            <p className="rounded-md bg-slate-50 px-4 py-8 text-center text-sm text-slate-600">
              No books matched. Try removing a filter or searching for a
              different title or author.
            </p>
          ) : (
            <>
              {/*
                One component, one set of styles. Two columns on mobile rather
                than one: book covers are tall and narrow, so a single column
                wastes horizontal space and pushes the third result below the
                fold.
              */}
              <ul className="grid grid-cols-2 gap-x-4 gap-y-8 sm:grid-cols-3 lg:grid-cols-4 xl:grid-cols-5">
                {data.items.map((item, index) => (
                  <li key={item.id}>
                    <BookCard item={item} priority={index < 5} />
                  </li>
                ))}
              </ul>

              <div className="mt-10 flex justify-center">
                <Pagination page={data.page} params={params} />
              </div>
            </>
          )}
        </div>
      </div>
    </div>
  );
}
