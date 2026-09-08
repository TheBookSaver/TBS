import Link from "next/link";
import type { PageInfo } from "@/lib/api/types";
import { buildSearchUrl, type SearchParams } from "@/lib/search-url";

type Props = {
  page: PageInfo;
  params: SearchParams;
};

/**
 * Numbered pagination.
 *
 * Real links to real URLs, which is the only pagination pattern a crawler can
 * follow. Infinite scroll would give better perceived UX and would hide the
 * entire catalogue beyond page 1 from search engines — for a site whose
 * growth depends on organic discovery of individual books, that trade is not
 * worth making.
 */
export function Pagination({ page, params }: Props) {
  if (page.totalPages <= 1) return null;

  const current = page.page;
  const windowed = buildPageWindow(current, page.totalPages);

  const linkClass =
    "inline-flex min-w-9 items-center justify-center rounded px-2.5 py-1.5 text-sm transition-colors";

  return (
    <nav aria-label="Pagination" className="flex flex-wrap items-center gap-1">
      {current > 1 && (
        <Link
          href={buildSearchUrl({ ...params, page: current - 1 })}
          // Kept as a hint for assistive technology. Google no longer uses
          // rel=prev/next for indexing, but screen readers still expose it.
          rel="prev"
          className={`${linkClass} text-slate-700 hover:bg-slate-100`}
        >
          ← Previous
        </Link>
      )}

      {windowed.map((p, i) =>
        p === null ? (
          <span
            key={`gap-${i}`}
            className="px-1 text-sm text-slate-400"
            aria-hidden="true"
          >
            …
          </span>
        ) : p === current ? (
          <span
            key={p}
            aria-current="page"
            className={`${linkClass} bg-slate-900 font-medium text-white`}
          >
            {p}
          </span>
        ) : (
          <Link
            key={p}
            href={buildSearchUrl({ ...params, page: p })}
            className={`${linkClass} text-slate-700 hover:bg-slate-100`}
          >
            {p}
          </Link>
        ),
      )}

      {current < page.totalPages && (
        <Link
          href={buildSearchUrl({ ...params, page: current + 1 })}
          rel="next"
          className={`${linkClass} text-slate-700 hover:bg-slate-100`}
        >
          Next →
        </Link>
      )}
    </nav>
  );
}

/**
 * Produces a compact page window: first, last, and a run around the current
 * page, with nulls marking elided ranges.
 *
 * Rendering all pages would emit hundreds of links on a large result set,
 * which bloats the HTML and dilutes the value of every other link on the page.
 */
function buildPageWindow(current: number, total: number): (number | null)[] {
  const span = 2;
  const pages = new Set<number>([1, total]);

  for (let p = current - span; p <= current + span; p++) {
    if (p >= 1 && p <= total) pages.add(p);
  }

  const sorted = [...pages].sort((a, b) => a - b);
  const result: (number | null)[] = [];

  let previous = 0;
  for (const p of sorted) {
    if (previous && p - previous > 1) result.push(null);
    result.push(p);
    previous = p;
  }

  return result;
}
