/**
 * Client-side consent state.
 *
 * Read from a readable cookie rather than fetched, so the banner can decide
 * whether to appear without a network round trip and without making the
 * server-rendered HTML depend on the visitor. That is what keeps every page
 * eligible for the ISR cache.
 *
 * This is a convenience mirror. The authoritative, auditable record is the row
 * in web.consent_records; nothing security- or compliance-relevant is decided
 * from the cookie alone.
 */

export const CONSENT_COOKIE = "tbs_consent";

/** Must match ConsentService.CurrentPolicyVersion on the server. */
export const CURRENT_POLICY_VERSION = "2026-02-v1";

export type ConsentDecision = {
  analytics: boolean;
  marketing: boolean;
  version: string;
};

/**
 * Parses the decision cookie, or returns null when there is no usable one.
 *
 * Null means the banner shows. Every failure path — missing, malformed, or
 * recorded against superseded policy text — returns null, because consent is
 * opt-in and anything we cannot positively verify has to count as refusal.
 */
export function readConsentCookie(): ConsentDecision | null {
  if (typeof document === "undefined") return null;

  const raw = document.cookie
    .split("; ")
    .find((c) => c.startsWith(`${CONSENT_COOKIE}=`))
    ?.slice(CONSENT_COOKIE.length + 1);

  if (!raw) return null;

  const parts = Object.fromEntries(
    decodeURIComponent(raw)
      .split("|")
      .map((p) => p.split("=") as [string, string]),
  );

  const version = parts.v;
  if (!version) return null;

  // A decision against older banner text is not consent to the current
  // purposes, so the banner reappears when the version is bumped.
  if (version !== CURRENT_POLICY_VERSION) return null;

  return {
    analytics: parts.a === "1",
    marketing: parts.m === "1",
    version,
  };
}

/** Whether analytics may run. Anything unverifiable is a no. */
export function hasAnalyticsConsent(): boolean {
  return readConsentCookie()?.analytics === true;
}
