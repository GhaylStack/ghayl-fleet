# Fleet module

Fleet adds persisted vehicle operations to GhaylStack's existing identity, tenant and organizational scope foundations. It supports personal, team and organization workspaces. A workspace always belongs to a resolved tenant; an optional organizational unit makes a record shared within that workspace, never public or cross-tenant.

The typed API is documented in [API-CONTRACT.md](API-CONTRACT.md). The source of truth for JSON fields is `Modules.Fleet.Contracts/FleetContracts.cs`. The API prefix is `/api/v1/fleet`.

## Operational model

Vehicle ownership and temporary assignment are separate records. An assignment has a half-open start/end interval and a beneficiary unit. It does not change the owner. A beneficiary may operate an assigned vehicle within the granted scope and time period; ownership updates stay within the owner's Manage scope. Overlapping assignments and trips are rejected.

Technical condition is separate from availability. A vehicle can be technically ready while reserved or on a trip. Dispatch checks its technical condition, recorded registration/insurance expiry, unresolved safety restrictions, driver activity and licence expiry, resource conflicts, and any temporary assignment period. Unrecorded document dates are optional; the application does not certify jurisdiction-specific legal compliance or match licence categories to local vehicle classes.

Trip approval is a workspace policy. A new request becomes approved immediately when approval is disabled, or waits for a permitted approval when enabled. Scheduling, starting, completing and cancellation are explicit state transitions with revision checks. Completing a trip records actual odometer distance and completion time; planned times do not substitute for actual completion in cost reports.

Failed inspections preserve their checklist and defect notes. Blocking defects require a linked work order and remove the vehicle from operation. Completing that work order requires safety confirmation. Completing one repair does not release a vehicle that has other unresolved blocking work. Date, distance and engine-hour service reminders are independent thresholds; any reached threshold makes the reminder due. Completing a reminder records completion without inventing a workshop repair or recurring schedule.

Inventory changes use immutable stock movements. Receipts, issues, returns and signed adjustments run inside the same tenant transaction used for their balance check. Negative stock is rejected. A return against a work order cannot exceed what was issued to that order. Receipts update the weighted average unit cost. A completed work order's actual cost is an explicitly supplied total, including parts; reports do not add inventory movement costs again.

Fuel entries represent liquid fuel in litres. Electric vehicles can use vehicle, trip and maintenance functions, but charging energy, live telemetry, GPS tracking, route optimization and predictive AI are not implemented. The API rejects attempts to record litres against an electric vehicle. Backdated fuel entries must preserve the order of recorded odometer readings and never lower the vehicle's current reading.

## Authorization and consistency

| Permission | Operations |
| --- | --- |
| `Permissions.Fleet.View` | Scoped lists, dashboards, reports and exports |
| `Permissions.Fleet.Manage` | Vehicles, drivers, temporary assignments and imports |
| `Permissions.Fleet.Dispatch` | Trip lifecycle and fuel entries |
| `Permissions.Fleet.Maintain` | Inspections, work orders, service reminders and inventory |
| `Permissions.Fleet.Approve` | Approval of requests awaiting approval |
| `Permissions.Fleet.Settings` | Workspace policy and display preferences |

All permissions reuse the existing permission service. Fleet registers its operations with the organization's scoped permission catalog. Operation-specific lookups use that operation's grants and do not require broad organization administration permissions. A Manage lookup returns owned vehicles; operating lookups can include active temporary assignments.

Every Fleet entity uses the framework's default tenant query filter. Relationships between Fleet entities include `TenantId` in the database foreign key. Tenant-scoped unique indexes protect codes, registrations, licences and SKUs. Records use optimistic revision tokens. Writes also take the existing organization transaction lock for the tenant, so organizational scope changes, scheduling checks and stock updates cannot interleave into inconsistent outcomes. Independent tenants do not share that lock.

Vehicle imports validate a maximum of 500 rows per batch and return row errors. Preview mode persists no vehicle or activity records. A validated commit is atomic. CSV export quotes fields and neutralizes spreadsheet formula prefixes; it applies the caller's scope and caps one export at 50,000 vehicles.

Business errors use localized ProblemDetails with stable codes. English and Arabic catalogs also cover validation field labels. Activity records retain entity and action codes plus a record label, allowing the interface to compose translated descriptions. Reports use inclusive calendar dates in the workspace time zone, including skipped and repeated local midnights. Stored measurement units are kilometres, litres and engine hours with up to three decimal places; `mi` and US `gallon` are display preferences. Currency changes are prevented after financial records exist.

## Persistence and verification

`FleetDbContext` lives in the `fleet` schema. The initial migration, designer and model snapshot live in `src/Host/GhaylFleet.Migrations.PostgreSQL/Fleet`. `FleetDbInitializer` applies explicit migrations and does not create demo records. It does not use `EnsureCreated`.

The test project is `src/Tests/Fleet.Tests`. It includes rules, localization, model/snapshot checks, tenant and organization isolation, composite foreign-key enforcement, concurrent reservations, concurrent stock issues, stale revisions, safety restrictions, configurable approval, assignments, atomic imports, EV fuel rejection and report time-zone boundaries. Persistence scenarios require a real PostgreSQL connection through `FLEET_TEST_CONNECTION`; without it, those scenarios are visibly skipped.

For a machine with PostgreSQL binaries and the repository's .NET SDK available:

```bash
dotnet build src/Tests/Fleet.Tests/Fleet.Tests.csproj
FLEET_POSTGRES_BIN=/path/to/postgresql/bin python3 scripts/with-postgres.py -- \
  dotnet test src/Tests/Fleet.Tests/Fleet.Tests.csproj --no-build --no-restore
```

The wrapper starts a disposable database, passes credentials through the environment, runs the command, and removes the database afterward. It is an acceptance tool, not a deployment script. The repository's CI and live API acceptance checks provide the host-level integration gates.

To add a future Fleet migration after building the test startup:

```bash
dotnet ef migrations add DescriptiveFleetChange \
  --context GhaylFleet.Modules.Fleet.Data.FleetDbContext \
  --project src/Host/GhaylFleet.Migrations.PostgreSQL/GhaylFleet.Migrations.PostgreSQL.csproj \
  --startup-project src/Tests/Fleet.Tests/Fleet.Tests.csproj \
  --output-dir Fleet --no-build
```

`FleetMigrationFactory` delegates to the module's design-time factory, so migration scaffolding does not boot the API or depend on an authenticated session. Keep generated migrations with the source change, review their SQL effects, and rerun the real persistence tests.

## Backend acceptance — 2026-12-05

The local backend acceptance run used .NET SDK 11.0.100 and a real, disposable PostgreSQL 18 cluster. The Fleet module, its dependencies, the central migrations assembly and `Fleet.Tests` built with **zero warnings and zero errors**, with analyzers enabled. Migration `20261205092859_InitialFleet` created the twelve Fleet tables; the current model matches its committed snapshot.

The final test run passed **46 tests, with zero failures and zero skipped tests**:

| Test class | Passed | Evidence covered |
| --- | ---: | --- |
| `FleetPersistenceTests` | 16 | Real migration and persistence; tenant filters and composite foreign keys; scoped search/export/reporting; concurrent bookings, revisions and stock issues; inspection safety; approval and completion; temporary assignments; service thresholds; atomic imports; fuel/currency; repeated midnight reporting; EV fuel rejection |
| `FleetRulesTests` | 27 | Interval boundaries; stock invariants; precision and odometer rules; revision checks; document/licence validity; failed inspections; CSV formula protection; localized errors |
| `FleetModelTests` | 2 | Tenant and concurrency metadata for all twelve entities; explicit migration snapshot consistency |
| `FleetAuthorizationTests` | 1 | Fleet unit lookups honor the operation grant without requiring Organizations.View; missing and invalid permissions are rejected |

The localization test is included in the 27 rule tests, not an additional test. It checks English/Arabic messages and validation field identifiers. The module ships matching English and Arabic catalogs with **129 entries each**: 83 business messages, 44 field labels and two generated interface labels. Activity descriptions use record labels plus action/entity codes so the interface can compose its own translated text.

The acceptance commands, after restoring the pinned dependencies, were:

```bash
dotnet build src/Tests/Fleet.Tests/Fleet.Tests.csproj --no-restore \
  --disable-build-servers -m:1 -nr:false -p:UseSharedCompilation=false

FLEET_POSTGRES_BIN=/path/to/postgresql/bin python3 scripts/with-postgres.py -- \
  dotnet test src/Tests/Fleet.Tests/Fleet.Tests.csproj --no-build --no-restore \
  --disable-build-servers -m:1 -nr:false -p:UseSharedCompilation=false \
  --logger 'trx;LogFileName=fleet-tests.trx'
```

The restricted local runner additionally used `AWS_EC2_METADATA_DISABLED=true`, `NUGET_CERT_REVOCATION_MODE=offline`, `DOTNET_CLI_TELEMETRY_OPTOUT=1`, `DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=true` and `DOTNET_CLI_USE_MSBUILD_SERVER=0`, with local NuGet sources. These prevent unnecessary discovery/network activity and unsupported build-server sockets; they do not relax application authorization or compiler analysis.

This evidence validates the backend module and database scenarios. The release build, live authenticated API acceptance, integrated browser acceptance and final launch decision remain separate repository gates. The repository stays private until its owner authorizes public release.
