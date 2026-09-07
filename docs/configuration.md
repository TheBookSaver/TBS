# Configuration and Secrets

No secret is stored in this repository. `appsettings.json` holds non-secret
defaults only: poll intervals, batch sizes, and service addresses that are the
same for every developer.

This is a change from the legacy solution, where `appsettings.json` carried
connection strings complete with a `Password=` field. Every committed value
there was a `changeme` placeholder, so nothing was actually leaked, and
`docker-compose.prod.yml` already injected real values via `${VAR}`. The problem
was structural rather than an incident: a file that normally contains a password
field is a file where a real password eventually gets committed. See
`audit-findings.md` section 3.3.

---

## 1. Where configuration comes from

.NET applies configuration sources in order, with later sources overriding
earlier ones:

1. `appsettings.json` — non-secret defaults, committed.
2. `appsettings.{Environment}.json` — non-secret environment overrides, committed.
3. **User secrets** — developer machine, never committed. Development only.
4. **Environment variables** — how everything is supplied in containers and production.

In production those environment variables originate from a SOPS-encrypted file
decrypted on the target host; see section 4. The application itself only ever
reads environment variables.

A double underscore in an environment variable maps to the `:` separator:
`ConnectionStrings__PostgreSQL` sets `ConnectionStrings:PostgreSQL`.

---

## 2. Required settings

### Connection strings

| Key | Used by | Notes |
|---|---|---|
| `ConnectionStrings:PostgreSQL` | every worker, CoreApi, Admin, Migrator | Operational database `thebooksaver` |
| `ConnectionStrings:UsersDb` | Web.Api, Web.Identity, Web.Migrations | Identity database `thebooksaver_users` |
| `ConnectionStrings:OpenLibraryDb` | OpenLibrary import (not yet built) | Reference database `thebooksaver_openlibrary` |
| `ConnectionStrings:ClickHouseA` | MerchantFeed, LakeProcessor, PriceCollector, CorrelationSync, CoreApi | Raw catalogue and correlation mapping |
| `ConnectionStrings:ClickHouseB` | PriceCollector, ElasticSync, Web.Api | Real-time prices and clicks |

### Service addresses

| Key | Used by |
|---|---|
| `Elasticsearch:Url` | ElasticSync, Web.Api |
| `Redpanda:BootstrapServers` | Correlation, CorrelationSync |
| `Redpanda:ConsumerGroupId` | CorrelationSync |
| `ApiBaseUrl` | Admin, Monitor |

### Genuine secrets

These must never appear in a committed file, including in an example.

| Key | Used by | Notes |
|---|---|---|
| `ApiKey` | CoreApi, Admin, Monitor | Shared internal key. Compared in constant time; see `ApiKeyMiddleware`. |
| `Authentication:Google:ClientId` | Web.Identity | Google sign-in is skipped entirely when unset |
| `Authentication:Google:ClientSecret` | Web.Identity | |
| `ClickTracking:IpHashSecret` | Web.Api | Salt for IP hashing. Rotating it deliberately breaks correlation of old click records to new ones, which is the point. |

---

## 3. Development setup

Use user secrets rather than editing `appsettings.json`, so a credential cannot
be committed by accident:

```
cd src/Services/TBS.Services.PriceCollector
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:PostgreSQL" "Host=localhost;Port=5432;Database=thebooksaver;Username=tbs;Password=..."
dotnet user-secrets set "ConnectionStrings:ClickHouseA" "Host=localhost;Port=8123;Database=thebooksaver"
```

User secrets live outside the repository, under
`%APPDATA%\Microsoft\UserSecrets\` on Windows.

Alternatively, set environment variables for the session. This is closer to how
production runs and is often simpler when starting several services at once:

```
$env:ConnectionStrings__PostgreSQL = "Host=localhost;Port=5432;Database=thebooksaver;Username=tbs;Password=..."
```

### EF Core tooling

`TbsIdentityDbContextFactory` requires `ConnectionStrings:UsersDb` and has no
fallback. That is deliberate: the legacy version fell back to
`Username=postgres;Password=postgres`, which is harmless for
`dotnet ef migrations add` but not for `dotnet ef database update`, which
connects and would silently target whatever was listening on localhost with
those credentials.

---

## 4. Container and production setup

Two separate questions, often conflated: how a secret is **stored at rest**, and
how it **reaches the process**. The answer to the second is always environment
variables. The answer to the first differs between development and production.

### Delivery — environment variables, everywhere

Every value is supplied as an environment variable. `docker-compose.yml` reads
them from the host environment or an `.env` file placed next to it:

```yaml
environment:
  ConnectionStrings__PostgreSQL: "Host=postgres;Port=5432;Database=thebooksaver;Username=tbs;Password=${POSTGRES_PASSWORD}"
  ConnectionStrings__ClickHouseA: "Host=clickhouse-a;Port=8123;Database=thebooksaver"
  ApiKey: "${TBS_API_KEY}"
```

`.env` is listed in `.gitignore`. `.env.example` documents the variable names
with empty values and is safe to commit.

### Storage at rest — `.env` in development, SOPS in production

In development the `.env` file is the store. It is uncommitted, and its contents
are local throwaway credentials for local containers.

That does not work for staging and production, where the values are real and
several people need to deploy. ADR-0016 specifies **SOPS with age**: secrets are
committed to the repository *encrypted*, and the decryption keys exist only on
the target hosts. The file is versioned alongside the code that consumes it,
diffable in review as a list of keys, and unreadable to anyone without a host
key.

The deployment path is therefore:

```
secrets.enc.yaml (committed, encrypted)
  -> sops -d on the target host, using the host's age key
    -> .env
      -> environment variables
        -> IConfiguration
```

Nothing about the application changes between the two. A service only ever sees
environment variables and has no awareness of SOPS.

> **Status:** ADR-0016 is `Proposed`, and the SOPS tooling and age keys are not
> yet provisioned. Until they are, staging and production do not exist and `.env`
> on a developer machine is the only store in use. Do not put a real credential
> in a `.env` file that is shared or copied to a server — that is the gap SOPS
> closes, and it stays open until then.

---

## 5. Verifying

The build fails on a missing option rather than starting with a bad default:
options are bound with `ValidateOnStart`, and the health check registration
helpers throw at startup if a connection string they need is absent.

To check for accidentally committed secrets:

```
git grep -nE "Password\s*=\s*[^;\"$]" -- "*.json" "*.cs" "*.yml"
```

A match on anything other than a `${VAR}` reference or a documentation comment
should be treated as an incident.
