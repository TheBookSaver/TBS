type Props = {
  data: Record<string, unknown>;
};

/**
 * Emits a JSON-LD block.
 *
 * Rendered server-side into the initial HTML rather than injected by script,
 * so it is present in the response Googlebot receives on first fetch. It is
 * also the only structured-data format Google recommends, and the only one
 * that does not depend on the surrounding markup staying in a particular
 * shape as the UI changes.
 *
 * JSON.stringify output is escaped for `<`, `>` and `&`. Without that a book
 * description containing "</script>" — which merchant feeds absolutely do
 * contain — would terminate the script element early and inject arbitrary
 * markup into the page.
 */
export function JsonLd({ data }: Props) {
  const json = JSON.stringify(data)
    .replace(/</g, "\\u003c")
    .replace(/>/g, "\\u003e")
    .replace(/&/g, "\\u0026");

  return (
    <script
      type="application/ld+json"
      // The content is serialised by us from typed data, never from raw user
      // input, and is escaped above.
      dangerouslySetInnerHTML={{ __html: json }}
    />
  );
}
