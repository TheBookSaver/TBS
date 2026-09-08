"use client";

import type { OfferDto } from "@/lib/api/types";
import { PriceLabel } from "./PriceLabel";
import { useRegion } from "./RegionProvider";
import { countryName } from "@/lib/region";

type Props = {
  offers: OfferDto[];
};

/**
 * Merchant offer table.
 *
 * Offers arrive cheapest-first from the API. They are NOT re-sorted by
 * shipping eligibility here: reordering would mean the cheapest price is not
 * the first row, which is the one thing a visitor to a price comparison site
 * expects to be true. Ineligible merchants are annotated instead.
 *
 * Eligibility is evaluated in the browser from the country list on each offer,
 * so the underlying product response stays identical for every visitor and
 * remains cacheable.
 */
export function OfferTable({ offers }: Props) {
  const { country, shipsToUser } = useRegion();
  if (offers.length === 0) {
    return (
      <p className="rounded-md bg-slate-50 px-4 py-6 text-sm text-slate-600">
        No merchant is currently offering this book. It may return — save it to
        your wishlist to be told when it does.
      </p>
    );
  }

  return (
    <div className="overflow-hidden rounded-lg border border-slate-200">
      <table className="w-full border-collapse text-left">
        <caption className="sr-only">
          Merchant offers, cheapest first
        </caption>

        <thead className="bg-slate-50 text-xs uppercase tracking-wide text-slate-500">
          <tr>
            <th scope="col" className="px-4 py-2 font-medium">Merchant</th>
            <th scope="col" className="px-4 py-2 font-medium">Price</th>
            <th scope="col" className="px-4 py-2 font-medium sr-only sm:not-sr-only">
              Availability
            </th>
            <th scope="col" className="px-4 py-2 font-medium">
              <span className="sr-only">Go to merchant</span>
            </th>
          </tr>
        </thead>

        <tbody className="divide-y divide-slate-100">
          {offers.map((offer) => {
            /*
              Tri-state, and the null case is the important one. null means
              "undetermined" — no region for this visitor, which is the normal
              situation for a crawler and for anyone who has not chosen one, or
              a merchant that has declared no restrictions. Both must render as
              an ordinary, available offer. Treating null as false would serve
              Googlebot a page where nothing is purchasable, and that render is
              the one that gets indexed.
            */
            const ineligible = shipsToUser(offer.shipsToCountries) === false;

            return (
              <tr
                key={offer.merchantId}
                className={ineligible ? "bg-slate-50/60" : undefined}
              >
                <td className="px-4 py-3">
                  <div className="flex items-center gap-2">
                    {offer.merchantLogoUrl ? (
                      // Plain img, not next/image: merchant logos come from
                      // arbitrary third-party hosts that cannot all be
                      // allow-listed in advance, and an unconfigured host
                      // makes next/image throw at render time.
                      // eslint-disable-next-line @next/next/no-img-element
                      <img
                        src={offer.merchantLogoUrl}
                        alt=""
                        width={20}
                        height={20}
                        className="h-5 w-5 shrink-0 rounded object-contain"
                        loading="lazy"
                      />
                    ) : null}
                    <span className="text-sm font-medium text-slate-900">
                      {offer.merchantName}
                    </span>
                  </div>
                </td>

                <td className="px-4 py-3">
                  <PriceLabel price={offer.price} />
                </td>

                <td className="px-4 py-3 text-sm text-slate-600">
                  {ineligible ? (
                    <span title={`Does not ship to ${countryName(country)}`}>
                      Not available in your region
                    </span>
                  ) : (
                    offer.availability ?? "—"
                  )}
                </td>

                <td className="px-4 py-3 text-right">
                  <a
                    href={offer.outPath}
                    /*
                      sponsored declares the commercial relationship, which
                      Google requires for affiliate links; nofollow stops
                      link equity flowing to the merchant. Omitting these on
                      a site that is entirely affiliate links risks a manual
                      penalty.

                      noopener is a security requirement with target=_blank:
                      without it the merchant page gets a handle on our window
                      via window.opener and can navigate it elsewhere.
                    */
                    rel="nofollow sponsored noopener"
                    target="_blank"
                    className="inline-flex items-center rounded-md bg-slate-900 px-3 py-1.5 text-sm font-medium text-white transition-colors hover:bg-slate-700"
                  >
                    View
                    <span className="sr-only"> at {offer.merchantName}</span>
                  </a>
                </td>
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}
