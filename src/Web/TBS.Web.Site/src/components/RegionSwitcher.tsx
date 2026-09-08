"use client";

import { useRegion } from "./RegionProvider";
import { SUPPORTED_COUNTRIES, SUPPORTED_CURRENCIES } from "@/lib/region";

/**
 * Region and display-currency switcher.
 *
 * Always visible, never a one-time prompt. Geolocation is a guess — VPNs,
 * mobile carriers and corporate proxies routinely place people in the wrong
 * country — so an unobtrusive, permanent control to correct it is the
 * difference between a helpful default and a trap.
 */
export function RegionSwitcher() {
  const { country, currency, setRegion } = useRegion();

  return (
    <div className="flex items-center gap-3 text-sm">
      <label className="flex items-center gap-1.5">
        <span className="text-slate-500">Deliver to</span>
        <select
          value={country ?? ""}
          onChange={(e) => setRegion({ country: e.target.value || null })}
          className="rounded border border-slate-300 bg-white px-2 py-1 text-slate-900"
        >
          {/*
            An explicit "not specified" option. Without it a visitor outside
            the listed countries would be forced to claim a region they are not
            in, and every offer would be filtered against the wrong list.
          */}
          <option value="">Anywhere</option>
          {SUPPORTED_COUNTRIES.map((c) => (
            <option key={c.code} value={c.code}>
              {c.name}
            </option>
          ))}
        </select>
      </label>

      <label className="flex items-center gap-1.5">
        <span className="text-slate-500">Show prices in</span>
        <select
          value={currency}
          onChange={(e) => setRegion({ currency: e.target.value })}
          className="rounded border border-slate-300 bg-white px-2 py-1 text-slate-900"
        >
          {SUPPORTED_CURRENCIES.map((c) => (
            <option key={c.code} value={c.code}>
              {c.code}
            </option>
          ))}
        </select>
      </label>
    </div>
  );
}
