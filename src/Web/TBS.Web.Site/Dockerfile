# Next.js frontend.
#
# Build context is the repository root (docker/docker-compose.yml uses
# context: ..), matching the .NET services, so paths below are repo-relative.

FROM node:24-alpine AS deps
WORKDIR /app
# Only the manifests, so this layer is cached and npm ci is skipped entirely
# unless dependencies actually changed.
COPY src/Web/TBS.Web.Site/package.json src/Web/TBS.Web.Site/package-lock.json ./
# npm ci installs exactly the lockfile, failing if it and package.json disagree.
# A container build must never silently resolve a different dependency tree
# than the one that was tested.
RUN npm ci

FROM node:24-alpine AS build
WORKDIR /app
COPY --from=deps /app/node_modules ./node_modules
COPY src/Web/TBS.Web.Site/ ./
# Disable telemetry at build time as well as runtime.
ENV NEXT_TELEMETRY_DISABLED=1
RUN npm run build

FROM node:24-alpine AS final
WORKDIR /app

ENV NODE_ENV=production
ENV NEXT_TELEMETRY_DISABLED=1
ENV PORT=3000
ENV HOSTNAME=0.0.0.0

# Run as an unprivileged user. The node image ships a "node" user for exactly
# this; the default of root would give a compromised render process
# unnecessary reach inside the container.
RUN addgroup -g 1001 -S nodejs && adduser -S nextjs -u 1001 -G nodejs

# The standalone output already contains the pruned server and its
# dependencies. Static assets and public files are not included in it and must
# be copied separately, or every stylesheet and image 404s.
COPY --from=build --chown=nextjs:nodejs /app/.next/standalone ./
COPY --from=build --chown=nextjs:nodejs /app/.next/static ./.next/static
COPY --from=build --chown=nextjs:nodejs /app/public ./public

USER nextjs
EXPOSE 3000

# 127.0.0.1, not localhost. In Alpine, localhost resolves to ::1 first, while
# Next.js binds IPv4 0.0.0.0 — so the check is refused and the container sits
# permanently unhealthy despite serving traffic correctly.
HEALTHCHECK --interval=30s --timeout=10s --start-period=40s --retries=3 \
  CMD wget --quiet --tries=1 --spider http://127.0.0.1:3000/ || exit 1

CMD ["node", "server.js"]
