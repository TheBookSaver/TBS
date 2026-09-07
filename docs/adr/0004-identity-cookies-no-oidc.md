# ADR-0004: ASP.NET Core Identity with cookies, no OIDC server

- **Status:** Accepted
- **Date:** 2026-08-28

## Context

The site needs shopper accounts (wishlists, price alerts) and merchant accounts
(access to commercial data for their own shop). Options ranged from
self-hosted ASP.NET Core Identity through a full OIDC server (Duende,
OpenIddict) to an external identity provider (Keycloak, Auth0, Entra).

The frontend is a separate Next.js application, which raised the usual question
of tokens versus cookies.

## Decision

ASP.NET Core Identity, self-hosted in `TBS.Web.Identity`, with **HttpOnly, Secure,
SameSite=Lax cookies**. No OIDC server.

Supporting decisions:

- **Same-origin.** nginx serves the site and proxies `/api/*` to the API, so the
  cookie needs no cross-site handling and no CORS configuration exists anywhere.
- **NIST-aligned password policy** — minimum length 10, no composition rules.
- **Mandatory TOTP for merchant accounts**, enforced by the `MerchantPanel`
  authorization policy rather than offered in a settings page.
- **Auth failures return 401/403**, not a 302 to an HTML login page.
- Security stamp validation interval reduced to 5 minutes.

## Consequences

### Positive

- An XSS bug cannot exfiltrate the session; `HttpOnly` cookies are unreadable
  from JavaScript. Tokens in `localStorage` are the most common auth
  vulnerability in this class of application.
- Sessions are revocable server-side immediately. A JWT is valid until expiry
  regardless of what you do.
- No identity server to configure, patch or keep alive.
- OpenIddict layers **on top of** ASP.NET Core Identity, so adding OIDC later
  reuses the same user table. This is not a one-way door.

### Negative / accepted costs

- No third-party API or mobile client can authenticate without adding an OIDC
  layer first.
- Cookie auth ties the frontend and API to one origin. Splitting them onto
  different hostnames later means revisiting cookie domain and CORS.

### Notes

`SameSite=Lax`, not `Strict`, is deliberate: Strict drops the cookie on the
return leg of the Google OAuth redirect and every social sign-in would fail
correlation. Lax still blocks cross-site POST, which is the CSRF case that
matters.

The 401/403 decision matters more than it looks. The default handler redirects to
an HTML page; a `fetch()` from Next.js would follow it and try to parse HTML as
JSON, surfacing a parse error instead of an auth error.
