import type { Metadata } from "next";
import Link from "next/link";
import { apiFetch } from "@/lib/api/client";
import type { SearchResponse } from "@/lib/api/types";
import { SearchBar } from "@/components/SearchBar";
import { BookCard } from "@/components/BookCard";

const SITE_URL = process.env.NEXT_PUBLIC_SITE_URL ?? "http://localhost:3000";

export const metadata: Metadata = {
  title: "The Book Saver — compare book prices in Ireland and the UK",
  description:
    "Compare book prices across merchants in Ireland and the UK. Find the cheapest offer, track price drops, and buy from the retailer you prefer.",
  alternates: { canonical: SITE_URL },
  robots: { index: true, follow: true },
};

export const revalidate = 900;

/**
 * Home page.
 *
 * Failure returns an empty list rather than throwing: this route has no
 * dynamic segments, so Next prerenders it during `next build`, which happens
 * in a container with no API running. Throwing would make the frontend image
 * unbuildable.
 */
async function getRecentDrops() {
  try {
    const data = await apiFetch<SearchResponse>(
      "/api/search?sort=BiggestDrop&pageSize=10",
      { revalidate: 900, tags: ["deals"] },
    );
    return data.items.filter((i) => i.priceDropped).slice(0, 10);
  } catch {
    return [];
  }
}

export default async function HomePage() {
  const drops = await getRecentDrops();

  return (
    <div className="mx-auto max-w-7xl px-4 py-10 sm:px-6 lg:px-8">
      <section className="mx-auto max-w-2xl text-center">
        <h1 className="text-3xl font-semibold tracking-tight text-slate-900 sm:text-4xl">
          Find the cheapest price for any book
        </h1>
        <p className="mt-3 text-slate-600">
          We compare prices across booksellers in Ireland and the UK, so you can
          buy from whoever is cheapest today.
        </p>

        <div className="mt-6">
          <SearchBar autoFocus />
        </div>

        <p className="mt-3 text-sm text-slate-500">
          Or{" "}
          <Link href="/search" className="underline hover:no-underline">
            browse the whole catalogue
          </Link>
          {" · "}
          <Link href="/deals" className="underline hover:no-underline">
            see today&apos;s price drops
          </Link>
        </p>
      </section>

      {drops.length > 0 && (
        <section className="mt-14">
          <div className="mb-4 flex items-baseline justify-between">
            <h2 className="text-xl font-semibold text-slate-900">
              Recent price drops
            </h2>
            <Link href="/deals" className="text-sm underline hover:no-underline">
              See all
            </Link>
          </div>

          <ul className="grid grid-cols-2 gap-x-4 gap-y-8 sm:grid-cols-3 lg:grid-cols-5">
            {drops.map((item, index) => (
              <li key={item.id}>
                <BookCard item={item} priority={index < 5} />
              </li>
            ))}
          </ul>
        </section>
      )}
    </div>
  );
}
