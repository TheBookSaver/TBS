# ADR-0024: Central Package Management pins transitive dependencies

- **Status:** Accepted
- **Date:** 2026-09-08
- **Extends:** ADR-0015

## Context

ADR-0015 adopted Central Package Management and recorded that it makes version
drift "structurally impossible rather than merely discouraged".

That claim is not true as it was configured. `CentralPackageTransitivePinningEnabled`
was left off, and CPM without it governs only the packages a project references
**directly**. A package pulled in transitively resolves to whatever version the
dependency graph asks for, regardless of the `PackageVersion` entry declared for
it. The entry is not overridden or warned about — it is simply not consulted.

The rebuild found four vulnerable packages. Three of them were reaching the
build this way, each with a `PackageVersion` entry that was being ignored:

| Package | Advisory | Declared | Actually restored |
|---|---|---|---|
| `OpenTelemetry.Api` | 2 × moderate | 1.15.3 | 1.10.0 |
| `Microsoft.OpenApi` | high | 2.7.5 | 2.0.0 |
| `Tmds.DBus.Protocol` | high | 0.21.3 | 0.20.0 |

The fix applied at the time was to add an explicit `PackageReference` in the
consuming project for each one, which forces the package to be direct and
therefore subject to the central version. That works, but it is per-project
version management reintroduced by hand — the practice ADR-0015 exists to
remove — and it only ever fixes the instances somebody has already found.

The argument for leaving pinning off is real and is why it was off during the
port: it applies the central versions to the whole transitive closure, so a
restore failure can originate in a package nobody references directly, and
mid-port that would have been hard to attribute among the porting churn. The
port is now complete, builds clean, and the tests pass, so that reasoning has
expired.

## Decision

Set `CentralPackageTransitivePinningEnabled` to `true`.

Remove the explicit `PackageReference` entries that were added purely to force a
transitive package to be direct. They become redundant: the central version now
applies without them. Entries that exist because a project genuinely uses the
package stay.

The security review question becomes "is the declared version safe", answerable
from one file, rather than "is the restored version safe", which is only
answerable from a restore graph.

## Consequences

### Positive

- A `PackageVersion` entry now means what ADR-0015 said it meant. The declared
  version is the restored version, directly or transitively.
- The three vulnerabilities above cannot recur silently. A transitive package
  cannot arrive at an older version than the one declared.
- `dotnet list package --vulnerable --include-transitive` becomes actionable:
  the remedy is always a one-line edit here.
- Hand-maintained explicit references disappear, along with the risk of removing
  one during a cleanup and silently reopening the downgrade.

### Negative / accepted costs

- **Every transitive package needing a version becomes the solution's problem.**
  Adding a package can now fail the restore over a dependency the solution never
  references directly, and with `TreatWarningsAsErrors=true` there is no warn-only
  middle ground.
- Upgrading one package can require declaring several unrelated ones in the same
  change, which makes some dependency bumps noisier than they were.
- A pinned transitive version can be *lower* than what a direct dependency wants,
  which surfaces as NU1605 rather than being silently accepted — correct, but it
  turns a previously invisible condition into a build break.

### Notes

Enabling this cost nothing at the time it was done. The restore produced no new
version errors, because the packages the transitive closure asked for were
already declared, and the solution built clean at zero warnings. The three
explicit references were then removed and the versions verified directly:
`Tmds.DBus.Protocol` resolves 0.21.3 and `Microsoft.OpenApi` resolves 2.7.5
with no direct reference present. That is the whole decision working — the
declaration alone is now sufficient.

The cost above is therefore a forecast rather than an observation, and it will
land on some future dependency change rather than this one.

The general lesson matches ADR-0015's own closing note about centralised
configuration. There the gap was that Dockerfiles had to be updated to match a
centralised file; here it is that the centralisation was narrower than the
sentence describing it. Both failures were invisible until something forced the
real inputs into view — a `.dockerignore` in the first case, a vulnerability
scan in the second.

Worth stating plainly: three of the four vulnerabilities found in the rebuild
existed because of this gap, not because of an out-of-date declaration. The
declarations were correct and were not being used.
