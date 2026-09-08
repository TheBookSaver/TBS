import Link from "next/link";
import type { FacetGroup } from "@/lib/api/types";
import { buildSearchUrl, toggleFacet, type SearchParams } from "@/lib/search-url";
import { formatCount } from "@/lib/format";

type Props = {
  facets: FacetGroup[];
  params: SearchParams;
};

/**
 * Facet navigation.
 *
 * Plain links, not checkboxes driving client-side state. Each one is a real
 * URL that renders server-side, which is what makes a filtered view
 * shareable, bookmarkable and — for the indexable facets — capable of ranking
 * on its own.
 *
 * Counts come from Elasticsearch aggregations over the entire result set. They
 * could not be computed in the browser: one page of 24 results knows nothing
 * about the other few thousand matches.
 */
export function FacetPanel({ facets, params }: Props) {
  const visible = facets.filter((f) => f.values.length > 0);

  if (visible.length === 0) return null;

  return (
    <aside aria-label="Filter results" className="space-y-6">
      {visible.map((facet) => (
        <section key={facet.key}>
          <h2 className="mb-2 text-sm font-semibold text-slate-900">
            {facet.label}
          </h2>

          <ul className="space-y-1">
            {facet.values.map((value) => {
              const href = buildSearchUrl(
                toggleFacet(params, facet.key, value.value),
              );

              return (
                <li key={value.value}>
                  <Link
                    href={href}
                    /*
                      Crawl budget control. Category and author pages are
                      intended landing pages and are followed normally.
                      Everything else is a refinement of an existing page, so
                      it is nofollowed to stop crawlers walking a combinatorial
                      explosion of filter permutations instead of the catalogue.
                      The server marks which is which so the rule lives in one
                      place.
                    */
                    rel={facet.indexable ? undefined : "nofollow"}
                    aria-current={value.selected ? "true" : undefined}
                    className={`flex items-center justify-between gap-2 rounded px-2 py-1 text-sm transition-colors ${
                      value.selected
                        ? "bg-slate-900 text-white"
                        : "text-slate-700 hover:bg-slate-100"
                    }`}
                  >
                    <span className="truncate">
                      {value.selected && (
                        <span aria-hidden="true" className="mr-1">
                          ✓
                        </span>
                      )}
                      {value.label}
                    </span>
                    <span
                      className={
                        value.selected
                          ? "text-xs text-slate-300"
                          : "text-xs text-slate-400"
                      }
                    >
                      {formatCount(value.count)}
                    </span>
                  </Link>
                </li>
              );
            })}
          </ul>
        </section>
      ))}
    </aside>
  );
}
