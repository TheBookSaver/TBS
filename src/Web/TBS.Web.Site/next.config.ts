import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  /**
   * Emits a self-contained server bundle with only the dependencies actually
   * reached, so the runtime image does not ship node_modules. Turns a
   * multi-hundred-megabyte image into a small one, which matters for deploy
   * time and for the attack surface of anything running publicly.
   */
  output: "standalone",

  /**
   * The Docker build context is the frontend directory, but the repo root sits
   * further up. Tracing from here stops Next.js walking out of the context
   * looking for a workspace root and emitting a lockfile warning.
   */
  outputFileTracingRoot: __dirname,

  // Never leak framework version details in response headers.
  poweredByHeader: false,

  /**
   * Trailing slashes are off so each page has exactly one URL. Serving both
   * /book/x and /book/x/ is duplicate content and splits link equity between
   * two addresses for the same page.
   */
  trailingSlash: false,

  /**
   * Cover images are served by their own nginx, not by Next.js.
   *
   * The API emits origin-relative URLs like /covers/00000f0b/detail, so the
   * browser asks the site for them. In production ADR-0016's nginx is the only
   * public door and routes that location itself; locally there is no such front
   * door, so the site proxies instead. Either way the URL the API emits is
   * unchanged, which is the point - the encoding of the path belongs to the
   * image pipeline, not to the frontend.
   *
   * TBS_COVERS_INTERNAL_URL is read at build/start time; the fallback matches
   * the compose service name.
   */
  async rewrites() {
    const covers = process.env.TBS_COVERS_INTERNAL_URL ?? "http://covers";

    return [
      {
        source: "/covers/:path*",
        destination: `${covers}/covers/:path*`,
      },
    ];
  },
};

export default nextConfig;
