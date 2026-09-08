"use client";

import type { PriceDto } from "@/lib/api/types";
import { formatMoney } from "@/lib/format";
import { useRegion } from "./RegionProvider";

type Props = {
  price: PriceDto | null | undefined;
  /** Prefixes "from", used on result cards where the figure is the cheapest offer. */
  from?: boolean;
  className?: string;
};

/**
 * Renders a price, with the merchant's own currency as the authoritative value.
 *
 * The approximate figure is computed in the browser rather than delivered by
 * the API. That is what keeps search and product responses identical for every
 * visitor and therefore cacheable — converting server-side would multiply the
 * cache by the number of supported currencies.
 *
 * The converted amount is deliberately secondary: smaller, muted, prefixed
 * with "≈". It is not payable — the merchant charges in their own currency,
 * the card issuer applies its own rate, and customs or shipping may apply.
 * Giving it equal weight would mislead, and price comparison sites are held to
 * a high standard on exactly this point.
 *
 * Nothing is shown when rates are missing or stale. An out-of-date conversion
 * presented as current is worse than none, because the visitor cannot tell.
 */
export function PriceLabel({ price, from = false, className = "" }: Props) {
  const { convert } = useRegion();

  if (!price) {
    return (
      <span className={`text-sm text-slate-500 ${className}`}>
        No offers yet
      </span>
    );
  }

  const approx = convert(price.amount, price.currency);

  return (
    <span className={className}>
      <span className="block font-semibold text-slate-900">
        {from && <span className="font-normal text-slate-500">from </span>}
        {formatMoney(price.amount, price.currency)}
      </span>

      {approx && (
        <span
          className="block text-xs text-slate-500"
          title={`Approximate, converted at the European Central Bank reference rate. You pay ${formatMoney(price.amount, price.currency)}.`}
        >
          ≈ {formatMoney(approx.amount, approx.currency)}
        </span>
      )}
    </span>
  );
}
