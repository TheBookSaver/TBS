/**
 * Formats a money amount for display.
 *
 * The locale is fixed to en-GB rather than taken from the browser. Server and
 * client must produce byte-identical output or React reports a hydration
 * mismatch, and a visitor's locale is not known during server rendering. It
 * also keeps the ISR-cached HTML valid for every visitor, which a
 * per-user-locale format would not be.
 */
export function formatMoney(amount: number, currency: string): string {
  try {
    return new Intl.NumberFormat("en-GB", {
      style: "currency",
      currency,
      minimumFractionDigits: 2,
      maximumFractionDigits: 2,
    }).format(amount);
  } catch {
    // An unrecognised ISO code throws. Falling back to "12.99 XYZ" keeps the
    // amount visible and honest instead of blanking the price or, worse,
    // silently rendering it with the wrong symbol.
    return `${amount.toFixed(2)} ${currency}`;
  }
}

/** Formats an integer count with thousands separators. */
export function formatCount(value: number): string {
  return new Intl.NumberFormat("en-GB").format(value);
}
