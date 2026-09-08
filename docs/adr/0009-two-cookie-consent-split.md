# ADR-0009: Consent state is split across two cookies

- **Status:** Accepted
- **Date:** 2026-08-28

## Context

Under the ePrivacy Directive (PECR in the UK, S.I. 336/2011 in Ireland),
non-essential cookies require prior opt-in consent. Analytics and any
personalisation storage fall under this.

Two requirements pull in opposite directions:

- The consent record must not be tamperable from JavaScript.
- The **frontend** must know the current consent state to decide whether to load
  analytics — and it must know it without a blocking network request, on a page
  that is served from the ISR cache.

## Decision

Two cookies:

| Cookie | Flags | Purpose |
|---|---|---|
| `tbs_cs` | HttpOnly, Secure, SameSite=Lax | Authoritative consent state, server-read only |
| `tbs_consent` | Readable, Secure, SameSite=Lax | Mirror of the same state for client-side gating |

The server always reads `tbs_cs`. `tbs_consent` is a convenience mirror and is
never trusted for a decision that matters.

Every change is additionally written to `web.consent_records` with the version of
the policy text, the timestamp, and a hashed IP — the audit trail a regulator
would ask for.

Essential cookies are always on and cannot be rejected. The banner offers
Accept and Reject with equal prominence; there is no pre-ticked box and no
cookie wall.

## Consequences

### Positive

- The authoritative state cannot be altered by injected script.
- The page remains fully cacheable. Consent is read client-side from a readable
  cookie after hydration, so no per-visitor server render is required.
- The audit trail proves *what* was consented to, not merely that something was.

### Negative / accepted costs

- Two cookies must be written and expired together, or they desynchronise. All
  writes go through `ConsentService` for exactly this reason.
- A brief post-hydration window before analytics gating is evaluated. Correct
  behaviour: nothing loads until consent is confirmed present.

### Notes

The alternative — a single HttpOnly cookie read server-side — would have forced
the consent banner decision into the server render, making every page
visitor-specific and defeating ISR across the entire site. The split is what
allows strict cookie security and a fully cached site to coexist.
