# ADR-0015: Central Package Management across the solution

- **Status:** Accepted
- **Date:** 2026-08-28

## Context

The solution contains more than twenty projects. Before this decision, each
declared its own package versions. Version drift had already occurred — the same
package resolving to different versions in different projects — which produces
runtime behaviour that depends on which assembly happens to load first.

The repository also sets `TreatWarningsAsErrors=true`, so NuGet resolution
warnings such as NU1605 fail the build rather than being ignored.

## Decision

Adopt NuGet Central Package Management:

- `Directory.Packages.props` — every package version, declared once
- `Directory.Build.props` — shared MSBuild properties including the warnings-as-
  errors setting

Project files reference packages **without** version attributes.

## Consequences

### Positive

- One place to see and change every dependency version.
- Version drift becomes structurally impossible rather than merely discouraged.
- Security updates are a one-line change applying to the whole solution.
- Transitive downgrades surface as build failures instead of runtime surprises —
  which is how the Npgsql conflict in ADR-0011 was caught.

### Negative / accepted costs

- **Every Dockerfile must copy `Directory.Packages.props` and
  `Directory.Build.props` before `dotnet restore`.** Omitting them causes restore
  to fail with versionless `PackageReference` entries.
- A version bump affects all consumers simultaneously; there is no per-project
  pinning without an explicit override.

### Notes

The Dockerfile consequence was not theoretical. Eight Dockerfiles were missing
the `COPY` for these files, and the failure was masked locally because build
context was shipping pre-restored `obj/` directories. Adding a `.dockerignore`
made builds reproducible — and immediately exposed the missing copies.

This is the general pattern worth remembering: centralising configuration moves
required inputs into build contexts that must be updated to match.
