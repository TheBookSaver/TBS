import Link from "next/link";
import type { SearchResultItem } from "@/lib/api/types";
import { BookCover } from "./BookCover";
import { PriceLabel } from "./PriceLabel";

type Props = {
  item: SearchResultItem;
  /** Set for the first row so the largest contentful image loads eagerly. */
  priority?: boolean;
};

export function BookCard({ item, priority = false }: Props) {
  const href = `/book/${item.slug}-${item.id}`;

  return (
    <article className="group flex flex-col">
      <Link href={href} className="block focus:outline-none focus-visible:ring-2 focus-visible:ring-slate-900 rounded-md">
        <BookCover src={item.imageUrl} title={item.title} priority={priority} />
      </Link>

      <div className="mt-2 flex flex-1 flex-col">
        <h2 className="text-sm font-medium leading-snug text-slate-900">
          {/*
            The whole card is not a single link. Nesting the cover, title and
            any future action inside one anchor produces an enormous link label
            that screen readers announce in full, and it prevents adding a
            wishlist button later without nesting interactive elements.
          */}
          <Link href={href} className="hover:underline focus:outline-none focus-visible:underline">
            {item.title}
          </Link>
        </h2>

        {item.author && (
          <p className="mt-0.5 text-xs text-slate-500">{item.author}</p>
        )}

        <div className="mt-auto pt-2">
          <PriceLabel price={item.fromPrice} from />

          <div className="mt-1 flex items-center gap-2">
            {item.offerCount > 0 && (
              <span className="text-xs text-slate-500">
                {item.offerCount} {item.offerCount === 1 ? "offer" : "offers"}
              </span>
            )}

            {item.priceDropped && (
              /*
                Colour alone is never the signal: the arrow and the word carry
                the meaning for anyone who cannot distinguish the green.
              */
              <span className="inline-flex items-center rounded bg-emerald-50 px-1.5 py-0.5 text-xs font-medium text-emerald-700">
                ↓ Price drop
              </span>
            )}
          </div>
        </div>
      </div>
    </article>
  );
}
