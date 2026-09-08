/**
 * Product URL handling for /book/{slug}-{id}.
 *
 * The id is authoritative and the slug is decorative. Resolution ignores the
 * slug entirely, which is what allows a corrected title to change the URL
 * without turning the previously indexed one into a 404 — the old address
 * still resolves and is redirected to the new canonical form, carrying its
 * accumulated ranking with it.
 */

export type ParsedProductPath = {
  slug: string;
  id: number;
};

/**
 * Extracts the trailing numeric id.
 *
 * Anchored to the end rather than split on the first dash, because slugs
 * legitimately contain digits and dashes: "catch-22-1984" must resolve to id
 * 1984 with slug "catch-22", not to id 22.
 */
export function parseProductPath(segment: string): ParsedProductPath | null {
  const match = /^(.*)-(\d+)$/.exec(segment);
  if (!match) return null;

  const id = Number(match[2]);
  if (!Number.isSafeInteger(id) || id <= 0) return null;

  return { slug: match[1], id };
}

export function productPath(slug: string, id: number): string {
  return `/book/${slug}-${id}`;
}
