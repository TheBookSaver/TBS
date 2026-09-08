import { headers } from "next/headers";

/**
 * Base URL for API calls made on the server.
 *
 * Server-side rendering talks to the API over loopback rather than through
 * nginx and back in: it avoids a pointless network hop and TLS handshake on
 * every render, and it means SSR keeps working even if the public hostname is
 * unresolvable from inside the box.
 */
const SERVER_BASE_URL =
  process.env.TBS_WEB_API_INTERNAL_URL ?? "http://127.0.0.1:5000";

export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly path: string,
    message: string,
  ) {
    super(message);
    this.name = "ApiError";
  }
}

type ApiFetchOptions = {
  /**
   * ISR revalidation window in seconds. Undefined leaves Next.js defaults in
   * place; 0 disables caching for genuinely per-user responses.
   */
  revalidate?: number;
  /** Cache tags, so a price update can invalidate exactly the affected pages. */
  tags?: string[];
  /**
   * Forward the visitor's cookies. Required for anything user-specific —
   * auth, consent, region — and deliberately opt-in.
   *
   * Turning this on makes the response depend on the individual visitor, so it
   * must never be combined with a shared cache: doing so is how one user's
   * session leaks into another's page. Callers that set this get no-store.
   */
  forwardCookies?: boolean;
};

/**
 * Typed server-side fetch against TBS.Web.Api.
 *
 * Server-only. Browser code should call same-origin /api/* paths through nginx
 * instead, so the loopback address is never exposed and cookies are sent by the
 * browser as normal.
 */
export async function apiFetch<T>(
  path: string,
  options: ApiFetchOptions = {},
): Promise<T> {
  const { revalidate, tags, forwardCookies = false } = options;

  const requestHeaders: Record<string, string> = {
    Accept: "application/json",
  };

  if (forwardCookies) {
    // Next.js does not forward the incoming request's cookies automatically;
    // without this an authenticated page renders as anonymous.
    const incoming = await headers();
    const cookie = incoming.get("cookie");
    if (cookie) requestHeaders["Cookie"] = cookie;

    // Preserve the original client address so the API can geolocate the
    // visitor rather than seeing every request come from 127.0.0.1.
    const forwardedFor = incoming.get("x-forwarded-for");
    if (forwardedFor) requestHeaders["X-Forwarded-For"] = forwardedFor;
  }

  const response = await fetch(`${SERVER_BASE_URL}${path}`, {
    headers: requestHeaders,
    // A personalised response must never enter a shared cache.
    ...(forwardCookies
      ? { cache: "no-store" as const }
      : { next: { revalidate, tags } }),
  });

  if (!response.ok) {
    throw new ApiError(
      response.status,
      path,
      `API request failed: ${response.status} ${response.statusText}`,
    );
  }

  return (await response.json()) as T;
}

/**
 * Variant that returns null on 404 instead of throwing.
 *
 * A missing book is an ordinary outcome that should render a 404 page, not an
 * error boundary. Other failures still throw, so a broken API is never
 * mistaken for an empty catalogue.
 */
export async function apiFetchOrNull<T>(
  path: string,
  options: ApiFetchOptions = {},
): Promise<T | null> {
  try {
    return await apiFetch<T>(path, options);
  } catch (error) {
    if (error instanceof ApiError && error.status === 404) return null;
    throw error;
  }
}
