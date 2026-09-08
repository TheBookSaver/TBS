/**
 * Regions and currencies the site supports.
 *
 * Ireland and the UK at launch. The structure is a plain list so adding
 * Germany or Turkey is a data change here plus a currency in the API's
 * SupportedCurrencies — no routing or URL changes, because region is a
 * personalisation layer and never part of the URL.
 */

export const SUPPORTED_COUNTRIES: ReadonlyArray<{ code: string; name: string }> = [
  { code: "GB", name: "United Kingdom" },
  { code: "IE", name: "Ireland" },
];

export const SUPPORTED_CURRENCIES: ReadonlyArray<{ code: string; symbol: string }> = [
  { code: "GBP", symbol: "£" },
  { code: "EUR", symbol: "€" },
];

export function countryName(code: string | null): string | null {
  if (!code) return null;
  return SUPPORTED_COUNTRIES.find((c) => c.code === code)?.name ?? code;
}
