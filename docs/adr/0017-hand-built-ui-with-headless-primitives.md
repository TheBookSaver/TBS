# ADR-0017: UI components are hand-built; headless primitives only where focus management is hard

- **Status:** Proposed
- **Date:** 2026-08-30

## Context

The public site currently has twelve hand-written components and no design
system at all — `globals.css` is still the unmodified Next.js starter, so every
component styles itself with ad-hoc utilities. Before building out the remaining
UI (hub pages, wishlist, autocomplete, price filtering) we need a standing answer
to "which component library do we use", or the question gets re-litigated on
every new component and the answers drift.

The obvious candidates are Material UI and Fluent UI. Both are mature, both are
free for commercial use, and both are a poor fit here for reasons that are not
obvious until stated:

- They are **client-component libraries**. Nearly every component requires
  `"use client"`, which is in direct tension with the Server-Components-by-default
  rule and with keeping pages ISR-cacheable.
- They perform **CSS-in-JS at render time** (Emotion, Griffel), adding a second
  styling system alongside Tailwind and shipping runtime JavaScript for styling
  that Tailwind already does at build time.
- They solve a problem we mostly do not have. A price comparison site is
  overwhelmingly server-rendered lists, tables, links and text. The genuinely
  interactive surface is small.

The opposite extreme — build absolutely everything ourselves — was also
considered, on the grounds that it is best for SEO. That reasoning is wrong:
a headless library ships no markup and no styling, so a hand-written dialog and
a Radix dialog produce identical crawlable HTML. Hand-building costs nothing in
SEO terms but costs a great deal in **accessibility**, because the things
headless libraries actually solve — focus trapping and restoration,
`aria-activedescendant` wiring, roving tabindex, type-ahead, layered dismissal,
scroll locking without layout shift, `aria-live` announcements — are precisely
the things that are hard to get right by hand and that regress silently.

Accessibility is not optional here. It is a WCAG 2.2 AA commitment, and broken
keyboard navigation on the offer table is lost commission.

## Decision

**Build components ourselves by default. Adopt a headless primitive only when
the component has a focus-management or ARIA-state problem.**

The dividing line:

| Component is… | Approach |
|---|---|
| Content, layout or navigation | Hand-built, server component, semantic HTML |
| Interactive with focus/ARIA state | Headless primitive, styled with our tokens |

Concretely, hand-built and never a dependency: result cards, offer table, price
labels, pagination, facet links, sort links, breadcrumbs, price history chart
(inline SVG, server-rendered), structured data, hub pages, static content, forms,
region switcher.

Headless primitive expected: mobile filter drawer, search autocomplete, price
range slider, toasts, dialogs, dropdown menus, collapsible facet groups,
tooltips.

The chosen source is **Radix UI Primitives** (MIT), installed **per component**
rather than as a bundle, so the cost is proportional and each adoption is an
isolated, reversible decision. Where Radix has no primitive — the combobox
behind search autocomplete — `cmdk` or Downshift (both MIT) are acceptable.
Copying source in via shadcn/ui is preferred over taking a package dependency
where practical, since it keeps the code in-repo and under our own conventions.

Styling for both categories comes from one place: **Tailwind 4 design tokens
declared in `@theme` in `globals.css`**. No component library brings its own
theme.

Two constraints bind regardless of which side of the line a component falls on:

- **Navigation stays real anchors.** A primitive may provide the popup shell,
  but filter, sort, pagination and merchant links remain `<a href>` underneath,
  so the page works with JavaScript disabled and crawlers see real URLs.
  (ADR-0005, ADR-0008)
- **No styled runtime component libraries.** Material UI, Fluent UI, Chakra and
  equivalents are rejected, not deferred.

The detailed design programme this decision serves — tokens, page templates,
component inventory, acceptance criteria — is recorded in
`docs/The Book Saver-UI-UX-Package-Plan-30.08.2026.html`. That document is a plan and
may change; this record is the part that should not.

## Consequences

### Positive

- Client JavaScript stays proportional to actual interactivity, protecting LCP
  and INP on the pages that earn organic traffic.
- One styling system. Tokens are the single source of visual truth, so the
  hand-built and library-backed components cannot look like two different sites.
- Accessibility is bought where it is expensive to build and built where it is
  cheap, rather than being uniformly hand-rolled and uniformly slightly wrong.
- Per-component installs mean no framework-scale migration if a primitive is
  later replaced.
- No licence exposure: Radix, cmdk, Downshift, shadcn/ui and Tailwind are all
  MIT.

### Negative / accepted costs

- More components to write and maintain than an off-the-shelf library would
  require. Accepted: the components in question are mostly tables and links,
  where a library would add weight without adding correctness.
- No ready-made visual language. The token set has to be designed deliberately
  before the component work can start, which front-loads effort.
- The dividing line requires judgement on each new component and will
  occasionally be argued. That is preferable to either extreme applied blindly.
- A hand-built component that later turns out to need real focus management must
  be rewritten against a primitive rather than patched.

### Notes

Dark mode remains `prefers-color-scheme` only. A manual toggle is per-visitor
state, which would either break ISR caching or produce a flash of the wrong
theme; if it is ever wanted it must follow the `RegionProvider` pattern —
`useSyncExternalStore` with a blocking inline script setting a class on `<html>`.
This follows from ADR-0006 rather than being a new decision.

The client JavaScript budget for the product page is 100 kB gzipped. That number
is what makes this ADR enforceable rather than aspirational, and it should be
measured, not assumed.
