# ADR-0025: Cross-cutting service concerns live in a Foundation tier

- **Status:** Accepted
- **Date:** 2026-09-08

## Context

Seven background services and two APIs each need the same things at startup:
a database connection, health probes, logging and tracing, and options bound
from configuration and validated.

In the legacy solution each service wired these up itself. The results had
drifted. Health endpoints were registered inconsistently and several reported
healthy without checking anything, so an unreachable database showed as a
running service. Options were read directly from `IConfiguration` in some
services and bound in others, so a missing setting failed at first use rather
than at startup — in a background worker, that means a service that starts,
reports healthy, and then throws on its first poll.

The alternative to a shared tier is a template or a documented convention.
That was rejected because a convention is only as good as its most recent
copy-paste, and the drift above is what that looks like after two years.

## Decision

Two libraries below every service:

- **`TBS.ServiceDefaults`** — the startup surface. Registers logging and
  OpenTelemetry, binds options with `ValidateOnStart`, and provides health check
  registration helpers that throw at startup when a connection string they
  require is absent.
- **`TBS.Workers`** — the polling worker surface. `PollingWorkerBase` and the
  watermark processing types described in ADR-0026.

A service references these and adds only what is specific to it. Nothing in
either library knows about a specific service.

Health probes execute a real query against the dependency. A probe that cannot
fail is not a probe.

## Consequences

### Positive

- A new service starts correct rather than starting from a copy of whichever
  service was nearest.
- A missing or malformed setting fails the process at startup, where a deploy
  notices, instead of on the first poll.
- Observability is uniform across services without each one opting in.
- The two libraries are directly testable and carry 79 tests between them,
  which the previous per-service wiring never had.

### Negative / accepted costs

- **A change here affects every service simultaneously.** The blast radius is
  the whole solution, so the test coverage above is a requirement rather than a
  nicety.
- A service with a genuinely unusual startup need must either extend the shared
  path or bypass it. Bypassing reintroduces exactly the drift this prevents, so
  it should be visible in review.
- Two more projects in the dependency graph, and a service can no longer be read
  top to bottom from its own `Program.cs`.

### Notes

`TBS.ServiceDefaults` deliberately does not depend on any `TBS.DataAccess.*`
library. It exposes registration helpers that a service calls with its own
connection string. Depending on data access would put the whole data tier under
every service including those that do not use it.
