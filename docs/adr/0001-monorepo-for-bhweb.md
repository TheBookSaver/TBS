# ADR-0001: Keep TBS.Web in the existing monorepo

- **Status:** Accepted
- **Date:** 2026-08-28

## Context

The public website needs `TBS.DataModel`, `TBS.Common`, `TBS.DataAccess.Elastic` and
`TBS.DataAccess.ClickHouse`. It could live in its own repository, consuming those
libraries as published NuGet packages, or alongside them in the existing
solution.

At the time of the decision the repository had no `Directory.Build.props`, no
`Directory.Packages.props` and no NuGet feed — there was no packaging or
versioning infrastructure of any kind.

## Decision

Keep TBS.Web in the existing repository under `src/TBS.Web/`, consuming the shared
libraries by `ProjectReference`.

Enforce one rule: **dependencies point one way only.** `TBS.Web` may reference
`Libraries` and `Common`; nothing under `src/Services` may ever reference
`TBS.Web`.

## Consequences

### Positive

- A breaking change to a shared model is one commit and one pull request, and
  the compiler finds every consumer immediately.
- No package feed, no version bumping, no publish/consume cycle for libraries
  that are still changing weekly.
- Debugging steps straight into library code without Source Link or symbol
  packages.
- Consistent with the two existing UI projects, which are already in-repo.

### Negative / accepted costs

- The repository grows, and CI must build more than the website when the website
  changes.
- Nothing structurally prevents the dependency rule being broken; it relies on
  review discipline.

### Notes

The cost of being wrong is asymmetric. Extracting a project into its own
repository later is mechanical — move the folder, add a package feed. Merging two
repositories back together after they have diverged is painful. Starting as a
monorepo is the reversible choice.

Revisit if the website acquires a genuinely different release cadence, a separate
team, or a separate deployment lifecycle from the data platform.
