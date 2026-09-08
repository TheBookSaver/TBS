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
};

export default nextConfig;
