# ADR-0019: Open Library enrichment is limited to contributor authority and work clustering

- **Status:** Proposed
- **Date:** 2026-09-03

## Context

Open Library exposes far more than the catalogue needs: bibliographic records,
descriptions, subjects, cover images, edition histories, reading lists. Importing
"everything available" is the default failure mode of an enrichment integration —
it maximises cost and storage while most of the imported data never reaches a
visitor.

Deciding scope up front bounds the storage, the import time and the
reconciliation surface. It also makes the pipeline's value assessable rather
than assumed.

Assessed against what the catalogue already holds:

- `BookDocument` already carries `Authors`, `Publisher`, `Description`,
  `Isbn`, `PublicationYear`, `Format`, `Language`, `PageCount` and `ImageUrl`,
  filled "opportunistically from merchant feeds".
- `Contributor` explicitly cannot distinguish two people sharing a normalised
  name, and carries the standing restriction: *"Do not publish an indexable page
  backed by a contributor until authority anchoring exists."*
- Nothing in the catalogue can determine that two ISBNs are the same underlying
  work.

The last two are the only gaps merchant feeds can never close.

## Decision

Open Library enrichment is scoped to exactly two uses:

1. **Contributor authority** — resolving name-level contributor rows to
   person-level identities. This is the blocker on author pages.
2. **Work clustering** — establishing that distinct ISBNs are editions of the
   same underlying work.

Explicitly **out of scope**:

- **Cover images.** Not from the cover dumps, and not from the Covers API.
  Merchant-supplied `cover_image_url` remains the only source, with the existing
  null-to-placeholder fallback in `SearchMapper` and `ProductsController`.
- **Descriptions.** `BookDocument.Description` is already low-weighted in search
  because merchant descriptions are unreliable. A second unreliable source does
  not improve it.
- **Subjects, reading levels, edition histories and everything else.**

Bibliographic null-filling (`PublicationYear`, `PageCount`, `Language`,
`Format`) is permitted where a work clustering lookup has already been performed
and the value is absent, but is not itself a reason to perform a lookup.

## Consequences

### Positive

- Storage is bounded by what the catalogue actually renders, not by Open
  Library's corpus size.
- The cover image question is settled, avoiding a storage commitment that would
  exceed the entire metadata pipeline by an order of magnitude.
- The pipeline's value is testable: if author pages ship and edition links work,
  it paid for itself. Nothing else is claimed for it.

### Negative / accepted costs

- Fields Open Library covers better than merchants will remain weaker than they
  could be. Accepted; see ADR-0018.
- Scope will be re-litigated. "Open Library has X and it's free" is a recurring
  argument, and this record exists to answer it once.

### Notes

Cover images were considered and rejected on four grounds: the archives are an
order of magnitude larger than the metadata dumps; the overwhelming majority
would be for books no merchant carries; coverage is weakest on new releases,
which is where merchant covers are strongest; and image provenance is
substantially murkier than the bibliographic data's, which matters for a
commercial site. The Covers API remains available if this is revisited, and
would be the correct route — sized to the catalogue rather than to Open Library.
