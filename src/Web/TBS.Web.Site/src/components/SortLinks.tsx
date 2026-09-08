import Link from "next/link";
import { SORT_OPTIONS, buildSearchUrl, type SearchParams } from "@/lib/search-url";

type Props = {
  params: SearchParams;
};

/**
 * Sort control.
 *
 * Links rather than a <select> with an onChange handler, so sorting works
 * without JavaScript and each ordering has a real URL.
 *
 * Every option is nofollowed. A re-sorted page contains exactly the same
 * results as the default ordering, so it is duplicate content: there is
 * nothing for a crawler to gain by fetching all five variants of every
 * category page, and considerable crawl budget to lose.
 */
export function SortLinks({ params }: Props) {
  const active = params.sort ?? "Relevance";

  return (
    <nav aria-label="Sort results" className="flex flex-wrap items-center gap-1">
      <span className="mr-1 text-sm text-slate-500">Sort:</span>

      {SORT_OPTIONS.map((option) => {
        const isActive = option.value === active;

        return (
          <Link
            key={option.value}
            // Sorting always returns to page 1: the item that was on page 3
            // under one ordering is somewhere else entirely under another, so
            // keeping the offset would land the user on an arbitrary position.
            href={buildSearchUrl({ ...params, sort: option.value, page: undefined })}
            rel="nofollow"
            aria-current={isActive ? "true" : undefined}
            className={`rounded px-2.5 py-1 text-sm transition-colors ${
              isActive
                ? "bg-slate-900 text-white"
                : "text-slate-700 hover:bg-slate-100"
            }`}
          >
            {option.label}
          </Link>
        );
      })}
    </nav>
  );
}
