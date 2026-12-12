# Fleet module

Fleet adds persisted vehicle operations to GhaylStack's existing identity, tenant and organizational scope foundations. It supports personal, team and organization workspaces. A workspace always belongs to a resolved tenant; an optional organizational unit makes a record shared within that workspace, never public or cross-tenant.

The typed API is documented in [API-CONTRACT.md](API-CONTRACT.md). JSON fields are defined in `Modules.Fleet.Contracts/FleetContracts.cs`, `FleetFinanceContracts.cs` and `FleetAutomationContracts.cs`. The API prefix is `/api/v1/fleet`.

## Operational model

Vehicle ownership and temporary assignment are separate records. An assignment has a half-open start/end interval and a beneficiary unit. It does not change the owner. A beneficiary may operate an assigned vehicle within the granted scope and time period; ownership updates stay within the owner's Manage scope. Overlapping assignments and trips are rejected.

Technical condition is separate from availability. A vehicle can be technically ready while reserved or on a trip. Dispatch checks its technical condition, recorded registration/insurance expiry, unresolved safety restrictions, driver activity and licence expiry, resource conflicts, and any temporary assignment period. Unrecorded document dates are optional; the application does not certify jurisdiction-specific legal compliance or match licence categories to local vehicle classes.

Trip approval is a workspace policy. A new request becomes approved immediately when approval is disabled, or waits for a permitted approval when enabled. Scheduling, starting, completing and cancellation are explicit state transitions with revision checks. Completing a trip records actual odometer distance and completion time; planned times do not substitute for actual completion in cost reports.

Failed inspections preserve their checklist and defect notes. Blocking defects require a linked work order and remove the vehicle from operation. Completing that work order requires safety confirmation. Completing one repair does not release a vehicle that has other unresolved blocking work. Date, distance and engine-hour service reminders are independent thresholds; any reached threshold makes the reminder due. Completing a reminder records completion without inventing a workshop repair or recurring schedule.

Recurring maintenance is a separate rules resource. A rule can repeat by days, recorded kilometres, engine hours, or a combination; any reached bound makes an enabled rule due. The configured background job checks active, unexpired tenants every five minutes, and an authorized operator can run due rules manually. A due rule creates a real work order with one open occurrence protected by tenant locking and database uniqueness. Retries retain that active occurrence. Actual completion advances the next thresholds from the completion date/readings. Engine-hour rules require a completion reading. Pausing prevents future generation; cancelling an order does not pause its rule. Physical repairs, safety clearance and readings remain explicit operator actions.

Inventory changes use immutable stock movements. Receipts, issues, returns and signed adjustments run inside the same tenant transaction used for their balance check. Negative stock is rejected. A return against a work order cannot exceed what was issued to that order. Receipts update the weighted average unit cost. A completed work order's actual cost is an explicitly supplied total, including parts; reports do not add inventory movement costs again.

Fuel entries represent liquid fuel in litres. For electric and hybrid vehicles, use charging sessions to record kWh and actual cost. The Dashboard accepts individual sessions and validated CSV batches. Fuel-card reconciliation links evidence to a fuel entry without creating a charge. See the [integration guide](../../../docs/integrations/README.md) for optional ordered route estimates, approved device readings and the maintenance outlook. The API rejects attempts to record litres against an electric vehicle. Backdated fuel entries must preserve the order of recorded odometer readings and never lower the vehicle's current reading.

The additional expense ledger records insurance, registration, tolls, parking, lease, acquisition and other actual vehicle costs. It retains the date, workspace currency, final amount and vendor/reference/notes, with revision-checked corrections and activity records. Fuel and maintenance remain in their own records. Expense dates cannot be later than the workspace-local day, amounts are positive with three decimal places, and financial records lock currency changes. Temporary vehicle access permits the existing scoped reads but does not authorize owner-level financial corrections.

`/cost-summary` combines recorded fuel, charging sessions, completed work-order actual totals and additional expenses for accessible vehicles and an inclusive date interval. Inventory movements and estimates are excluded from the sum. It reports the seven additional categories, per-vehicle components and cost per recorded kilometre; the ratio is null without recorded completed-trip distance. Ownership/organizational filters follow the vehicle's current owning unit. Acquisition and lease entries retain the entered amounts. The Dashboard can compare actuals against a session-only straight-line depreciation estimate for one vehicle. Exchange-rate conversion and tax calculation remain outside the report.

Vehicle and part warranties retain the provider, policy reference, dates, optional odometer limit and user-entered coverage notes. A part warranty can reference an accessible vehicle for mileage comparison; both resources must share organizational scope. Status is computed as scheduled, active, expiring or expired using workspace-local dates and recorded odometer values, with explicit date/km warning codes. The response includes readable part identity. These bounds inform operators; they do not establish that a provider will cover a repair.

## Authorization and consistency

| Permission | Operations |
| --- | --- |
| `Permissions.Fleet.View` | Scoped lists, dashboards and reports. Report exports also require Reporting View and Export |
| `Permissions.Fleet.Manage` | Vehicles, drivers, temporary assignments, imports, charging, fuel-card reconciliation and owner-scope expenses |
| `Permissions.Fleet.Dispatch` | Trip lifecycle and fuel entries |
| `Permissions.Fleet.Maintain` | Inspections, work orders, service reminders, recurring rules, warranties and inventory |
| `Permissions.Fleet.Approve` | Approval of requests awaiting approval |
| `Permissions.Fleet.Settings` | Workspace policy and display preferences |

All permissions reuse the existing permission service. Fleet registers its operations with the organization's scoped permission catalog. Operation-specific lookups use that operation's grants and do not require broad organization administration permissions. A Manage lookup returns owned vehicles; operating lookups can include active temporary assignments.

Every Fleet entity uses the framework's default tenant query filter. Relationships between Fleet entities include `TenantId` in the database foreign key. Tenant-scoped unique indexes protect codes, registrations, licences and SKUs. Records use optimistic revision tokens. Writes also take the existing organization transaction lock for the tenant, so organizational scope changes, scheduling checks and stock updates cannot interleave into inconsistent outcomes. Independent tenants do not share that lock.

Vehicle imports validate a maximum of 500 rows per batch and return row errors. Preview mode persists no vehicle or activity records. A validated commit is atomic. CSV export quotes fields and neutralizes spreadsheet formula prefixes; it applies the caller's scope and caps one export at 50,000 vehicles.

Business errors use localized ProblemDetails with stable codes. English and Arabic catalogs also cover validation field labels. Activity records retain entity and action codes plus a record label, allowing the interface to compose translated descriptions. Reports use inclusive calendar dates in the workspace time zone, including skipped and repeated local midnights. Stored measurement units are kilometres, litres and engine hours with up to three decimal places; `mi` and US `gallon` are display preferences. Currency changes are prevented after financial records exist.

## Persistence and verification

`FleetDbContext` lives in the `fleet` schema. Explicit migrations, designers and the model snapshot live in `src/Host/GhaylFleet.Migrations.PostgreSQL/Fleet`. Expenses, warranties, recurring rules and their occurrences extend the same tenant-aware model. `FleetDbInitializer` applies explicit migrations and does not create demo records. It does not use `EnsureCreated`.

The test project is `src/Tests/Fleet.Tests`. It includes rules, localization, model/snapshot checks, tenant and organization isolation, composite foreign-key enforcement, concurrent reservations, concurrent stock issues, stale revisions, safety restrictions, configurable approval, assignments, atomic imports, EV fuel rejection and report time-zone boundaries. Finance cases exercise expense precision/currency/date rules, owner versus temporary access, revision races, scoped totals without double counting, nullable distance ratios, warranty boundaries and tenant-composite foreign keys. Recurrence cases exercise retries, occurrence uniqueness, scope, local dates and transactional completion. Persistence scenarios require a real PostgreSQL connection through `FLEET_TEST_CONNECTION`; without it, those scenarios are visibly skipped.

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

## Verification record

On 2026-12-05 the combined Fleet suite passed **75 tests with zero failures and zero skipped tests** on real disposable PostgreSQL. This includes the **13 finance tests** and the model/snapshot check for **16 tenant-aware entities**. The corresponding contracts/module/migrations/tests builds completed with **zero warnings and zero errors**, with analyzers enabled. See [competitive backend evidence](../../../docs/acceptance/competitive-backend.json).

The original core's earlier acceptance remains a historical baseline. [Delivery status](../../../docs/DELIVERY-STATUS.md) records exact tested commits, environments, counts and remaining gates; use that record rather than carrying an earlier full-solution or browser total forward to new code.

Builds keep compiler/analyzer checks enabled. Database verification runs the explicit migrations against disposable PostgreSQL and checks that the model matches its snapshot. Browser fixture tests, live authenticated API tests, installed-browser journeys and backup/restore tests establish different parts of the result. A module build alone does not prove a cold source-archive installation or recovery on the target host.

See [deployment and recovery](../../../docs/OPERATIONS.md) and [platform and integration limits](../../../KNOWN-LIMITATIONS.md).
