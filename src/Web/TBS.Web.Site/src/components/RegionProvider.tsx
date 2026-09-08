"use client";

import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  useSyncExternalStore,
  type ReactNode,
} from "react";
import type { FxRatesDto } from "@/lib/api/types";

export const REGION_COOKIE = "tbs_region";

type RegionState = {
  country: string | null;
  currency: string;
};

const DEFAULT_REGION: RegionState = { country: null, currency: "GBP" };

/**
 * Cookie-backed region store.
 *
 * The cookie is state owned outside React, so it is read through
 * useSyncExternalStore rather than copied into state inside an effect.
 * Assigning it in an effect would render once with the default, then again
 * with the real value — a cascading render that React 19 explicitly warns
 * about, and which would briefly show every offer as available before
 * re-filtering.
 *
 * getServerSnapshot returns the default, so the server-rendered markup and the
 * first client render agree and hydration is clean; React then swaps in the
 * client snapshot.
 */
const regionStore = {
  listeners: new Set<() => void>(),
  cached: null as { raw: string; value: RegionState } | null,

  subscribe(listener: () => void) {
    regionStore.listeners.add(listener);
    return () => regionStore.listeners.delete(listener);
  },

  notify() {
    regionStore.listeners.forEach((l) => l());
  },

  getSnapshot(): RegionState {
    const raw = typeof document === "undefined" ? "" : document.cookie;

    // Snapshots must be referentially stable between calls or React loops
    // forever, so the parsed value is memoised against the raw cookie string.
    if (regionStore.cached?.raw === raw) return regionStore.cached.value;

    const value = parseRegionCookie(raw) ?? DEFAULT_REGION;
    regionStore.cached = { raw, value };
    return value;
  },

  getServerSnapshot(): RegionState {
    return DEFAULT_REGION;
  },
};

type RegionContextValue = RegionState & {
  rates: FxRatesDto | null;
  setRegion: (next: Partial<RegionState>) => void;
  /**
   * Converts an amount into the visitor's chosen currency, or null when it
   * cannot be done honestly.
   */
  convert: (amount: number, from: string) => { amount: number; currency: string } | null;
  /** Whether a merchant ships to the visitor. Null means undetermined. */
  shipsToUser: (countries: string[]) => boolean | null;
};

const RegionContext = createContext<RegionContextValue | null>(null);

/**
 * Region, currency and FX state.
 *
 * All of it lives on the client. The alternative — resolving region on the
 * server and rendering prices already converted — would make every page vary
 * by visitor, which either fragments the ISR cache per country and currency or
 * leaks one visitor's regional view to another via a shared cache.
 *
 * Keeping it client-side also guarantees crawlers receive the complete,
 * unfiltered offer list, since no region is known during a crawl and nothing
 * is filtered out.
 */
export function RegionProvider({ children }: { children: ReactNode }) {
  const state = useSyncExternalStore(
    regionStore.subscribe,
    regionStore.getSnapshot,
    regionStore.getServerSnapshot,
  );

  const [rates, setRates] = useState<FxRatesDto | null>(null);

  useEffect(() => {
    const controller = new AbortController();

    fetch("/api/fx/rates", { signal: controller.signal })
      .then((r) => (r.ok ? r.json() : null))
      .then((data: FxRatesDto | null) => {
        if (data) setRates(data);
      })
      // Conversion is a convenience. If rates are unavailable the site simply
      // shows native prices, which are the authoritative ones anyway.
      .catch(() => undefined);

    return () => controller.abort();
  }, []);

  const setRegion = useCallback(
    (next: Partial<RegionState>) => {
      const merged = { ...regionStore.getSnapshot(), ...next };

      // Written optimistically so the UI updates immediately; the server
      // rewrites the same cookie with its own attributes on the round trip.
      document.cookie = `${REGION_COOKIE}=${encodeURIComponent(
        `c=${merged.country ?? ""}|x=${merged.currency}`,
      )}; path=/; max-age=31536000; samesite=lax`;

      regionStore.notify();

      void fetch("/api/region", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        credentials: "same-origin",
        body: JSON.stringify({
          countryCode: merged.country,
          currencyCode: merged.currency,
        }),
      }).catch(() => undefined);
    },
    [],
  );

  const convert = useCallback(
    (amount: number, from: string) => {
      if (!rates) return null;

      // Stale rates produce nothing at all. Showing an out-of-date conversion
      // as though it were current is worse than showing none, because the
      // visitor cannot tell the difference.
      if (rates.stale) return null;

      const target = state.currency;
      if (!target || target.toUpperCase() === from.toUpperCase()) return null;

      const fromRate = lookup(rates.rates, from);
      const toRate = lookup(rates.rates, target);
      if (fromRate == null || toRate == null || fromRate === 0) return null;

      // Rates are quoted against a single base, so cross-rates go via it.
      return { amount: (amount / fromRate) * toRate, currency: target };
    },
    [rates, state.currency],
  );

  const shipsToUser = useCallback(
    (countries: string[]): boolean | null => {
      // Both unknowns collapse to null, and null must render as an available
      // offer. Treating it as false would hide every offer from a visitor
      // whose region we simply have not established — including crawlers.
      if (!state.country) return null;
      if (!countries || countries.length === 0) return null;

      return countries.some(
        (c) => c.toUpperCase() === state.country!.toUpperCase(),
      );
    },
    [state.country],
  );

  const value = useMemo<RegionContextValue>(
    () => ({ ...state, rates, setRegion, convert, shipsToUser }),
    [state, rates, setRegion, convert, shipsToUser],
  );

  return <RegionContext.Provider value={value}>{children}</RegionContext.Provider>;
}

/**
 * Region context, or a safe inert fallback.
 *
 * Returning a no-op rather than throwing lets price components render in
 * server contexts and during the first paint without a provider: they show
 * native prices, which are correct on their own.
 */
export function useRegion(): RegionContextValue {
  return (
    useContext(RegionContext) ?? {
      country: null,
      currency: "GBP",
      rates: null,
      setRegion: () => undefined,
      convert: () => null,
      shipsToUser: () => null,
    }
  );
}

function lookup(
  rates: Record<string, number> | undefined,
  code: string,
): number | null {
  if (!rates) return null;

  const upper = code.toUpperCase();
  for (const [key, value] of Object.entries(rates)) {
    if (key.toUpperCase() === upper) return value;
  }
  return null;
}

function readRegionCookie(): RegionState | null {
  if (typeof document === "undefined") return null;
  return parseRegionCookie(document.cookie);
}

function parseRegionCookie(cookieString: string): RegionState | null {
  const raw = cookieString
    .split("; ")
    .find((c) => c.startsWith(`${REGION_COOKIE}=`))
    ?.slice(REGION_COOKIE.length + 1);

  if (!raw) return null;

  const parts = Object.fromEntries(
    decodeURIComponent(raw)
      .split("|")
      .map((p) => p.split("=") as [string, string]),
  );

  if (!parts.x) return null;

  return { country: parts.c || null, currency: parts.x };
}
