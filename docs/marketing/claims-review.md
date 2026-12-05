# Product claims review

**Reviewed: 2026-12-05. Scope: private release preparation.** This review compares the landing-page language with the implemented Dashboard source, API contract and Fleet service code. Source review remains distinct from execution evidence. The repository is private. The competitive package has passed local server and focused static-site checks; current combined-interface, full source-download/Production restore and target-environment acceptance remain separate gates. Earlier hosted results are labelled as historical below.

## Findings and corrections

| Topic | Source evidence reviewed | Result / action |
|---|---|---|
| AI and live tracking | Dashboard settings explicitly state that AI assistance and live tracking are not connected; Fleet API is operational-record based | Keep AI as a planned optional integration and telematics as not connected. The reviewed English and Arabic catalogs use the neutral “Optional integrations” / “تكاملات اختيارية” title. |
| Vehicle identifiers | `Vehicle` / `FleetVehicleDto` define code and registration; no VIN field exists in the reviewed contract | Removed a VIN reference from the site setup guide. Copy now asks users to check code and registration. |
| GhaylStack foundation | `FleetAccess` consumes identity permissions and organizational participants/scopes | Narrowed site wording to identity, permissions and organizational scopes. It no longer implies direct Fleet workflows for files or notifications. |
| CSV import | Existing preview/validate-only/confirmed import remains. The current extension maps custom columns and saves only source headers/field assignments in browser-local storage keyed by tenant and user | Say “map columns, review and validate before import,” with current UI acceptance stated separately. UTF-8 CSV is limited to 1 MB/500 rows with canonical km/engine-hour values and ISO dates. Do not imply saved CSV rows, cross-device sync, a server mapping registry, XLSX, bulk updates or rollback. |
| QR | Client generates the current application origin plus the vehicle route; the route is inside `ProtectedRoute`; server checks tenant and scope | Describe an authenticated record shortcut. Do not call it a public vehicle passport or native scanner. |
| Reports | `/cost-summary` adds seven-category expenses to fuel and completed work-order actual totals, without adding inventory/estimates again; distance is from visible completed trips and cost/km is null without distance | Describe recorded costs with date/vehicle/unit filters and category/vehicle breakdown. The original `/reports` contract remains narrower. Do not claim complete ownership costs, accounting, depreciation, currency conversion, forecasts or live sensor totals. |
| Expenses | The ledger records insurance, registration, tolls, parking, lease, acquisition and other final amounts, with local dates, workspace currency, metadata and revision-checked edits | This is an implemented server capability, included in the current finance tests. State its owner-level Manage permission and currency lock. Do not market the entered totals as a tax, financing or depreciation engine. |
| Warranties | Vehicle/part records use provider/policy information, start/expiry dates and optional odometer bounds; status is scheduled, active, expiring or expired | Describe recorded warranty bounds and warnings. The state does not approve a claim or establish provider coverage. Part odometer bounds require an associated vehicle. Current UI acceptance remains separate from passing server tests. |
| Maintenance | One-shot service plans remain available. Separate day/km/hour recurring rules create real work orders with one active occurrence and advance from actual completion | Recurring work-order generation is implemented and covered by the current PostgreSQL suite. Explain the five-minute job dependency, active/unexpired tenant scope, pause/resume and manual run. Do not imply physical repairs, telemetry, guaranteed timing or silent safety clearance. |
| Failed inspections | Failure results can create a linked work order; a blocking failure requires one; blocking work-order completion requires safety confirmation | Describe explicit follow-up and readiness review. Do not imply regulatory certification, AI photo validation or that any completed work certifies a vehicle. |
| Fuel | `CreateFuelEntryAsync` permits only liquid-fuel request types and rejects an electric vehicle with the localized `Fleet.ElectricFuelInvalid` error. The Dashboard fuel-type selector excludes `electric`, and the electric-vehicle fuel quick action is hidden | “Fuel log” is accurate. The site guide explicitly states that electric vehicles can use records/tasks/maintenance while charging sessions in kWh are unsupported. Do not advertise EV charging-session accounting or battery diagnostics. |
| Personal/team/organization modes | Settings persist mode, approval requirement and driver-assignment requirement separately | Tell users to review the working rules after choosing a mode. Do not imply that a mode itself creates an entire organizational workflow. |
| Guided setup | The current Dashboard path saves Fleet settings through the authenticated API; progress/checkpoints are local to the signed-in tenant/user in this browser | Mark the interface as under acceptance until its current journey passes. It does not provision tenants, grant permissions or synchronize progress across devices. Root provisioning remains an Admin responsibility. |
| Fuel quick action | A vehicle detail action used a different permission from the resource/API during review | Raised with the frontend owner; owner confirmed all fuel quick actions now use `Dispatch`. This review did not modify frontend files. |

## Evidence references

- [Fleet API contract](../../src/Modules/Fleet/API-CONTRACT.md) and [C# DTOs](../../src/Modules/Fleet/Modules.Fleet.Contracts/FleetContracts.cs)
- [Finance/warranty contracts](../../src/Modules/Fleet/Modules.Fleet.Contracts/FleetFinanceContracts.cs) and [recurring maintenance contracts](../../src/Modules/Fleet/Modules.Fleet.Contracts/FleetAutomationContracts.cs)
- [Dashboard API adapter](../../clients/dashboard/src/api/fleet.ts)
- [Dashboard settings](../../clients/dashboard/src/pages/fleet/settings.tsx), [vehicle record and QR](../../clients/dashboard/src/pages/fleet/vehicle.tsx), and [protected routes](../../clients/dashboard/src/routes.tsx)
- [CSV parser](../../clients/dashboard/src/pages/fleet/csv.ts) and [review/import dialog](../../clients/dashboard/src/pages/fleet/import-dialog.tsx)
- [Reporting service](../../src/Modules/Fleet/Modules.Fleet/Services/FleetService.Reporting.cs)
- [Finance service](../../src/Modules/Fleet/Modules.Fleet/Services/FleetService.Finance.cs), [automation engine](../../src/Modules/Fleet/Modules.Fleet/Services/FleetAutomationEngine.cs) and [tenant automation job](../../src/Modules/Fleet/Modules.Fleet/Jobs/FleetMaintenanceAutomationJob.cs)
- [Maintenance service](../../src/Modules/Fleet/Modules.Fleet/Services/FleetService.Maintenance.cs)
- [Resources service](../../src/Modules/Fleet/Modules.Fleet/Services/FleetService.Resources.cs)
- [Access control service](../../src/Modules/Fleet/Modules.Fleet/Services/FleetAccess.cs)

The observations above describe code and claims. The following section records separate execution evidence; source inspection alone does not establish production deployment acceptance.

## Current competitive-package execution evidence

The [current backend result](../acceptance/competitive-backend.json) records **75 passed / 0 failed / 0 skipped** in the combined Fleet suite against explicit migrations in real disposable PostgreSQL. It includes the existing 46 cases, **15 automation cases**, **13 finance cases** and one scoped-lookup case, with a **16-entity** model/snapshot check. Fleet, migrations, tests, API and DbMigrator builds completed with **0 warnings / 0 errors** and compiler/analyzer checks enabled. Source hashes identify the checked implementation.

The current server also passed a repeated **27-check real HTTP regression** for the existing authentication, persistence, operations and isolation journeys. It used the **Development API configuration** and disposable PostgreSQL. New finance/automation behavior has the PostgreSQL service-test evidence above; this 27-check regression does not by itself establish installed UI or Production Compose acceptance of those additions.

The combined current Dashboard interface, guided setup, saved CSV mappings and fresh source-archive Production install/restore journeys are still under acceptance. Their exact candidates and outcomes belong in [Delivery status](../DELIVERY-STATUS.md). Do not reuse the earlier full hosted counts below as if they exercised the new interface or the full installed package.

## Earlier core integration evidence

The following results describe earlier core candidates. They remain useful history and are not a fresh full-suite result for the competitive package.

The root integration workstream completed **27 real HTTP API checks** against explicitly migrated, disposable PostgreSQL with synthetic records. The [sanitized acceptance result](../acceptance/live-api.json) records `passed: true` and no failure on 2026-12-05. The checks include actual login, personal settings, persistence, stale revisions, Arabic conflicts, concurrent bookings/stock, a schedule/start/complete journey, failed-inspection follow-up, safety restrictions, invalid import/no partial writes, scoped export and actual-record summary/report output. A second tenant and conflicting-header cases verified list/detail/write isolation and JWT tenant precedence.

API and DbMigrator Release builds completed with **0 warnings / 0 errors**. The Fleet suite completed **46 tests with zero failures or skips** in the real PostgreSQL test environment: 16 persistence, 27 rules/localization, 2 model and 1 authorization. This evidence includes the state-normalization, repeated-midnight and EV fuel regressions discussed in this review.

Admin recorded a **262-test full pass plus 2 subsequent focused passes**; final lint has 0 errors / 8 inherited warnings and its build succeeded. Dashboard recorded **398/403 in its full local invocation**, with all five failures investigated and subsequently covered by targeted passes; final lint has 0 errors / 12 inherited warnings and its build succeeded. This is not a single 403/403 Dashboard run. Its exact sequence and fixture limitations are preserved in [Dashboard verification](dashboard-verification.md). Both clients' `npm audit --omit=dev` reports show **0 runtime vulnerabilities** at this checkpoint.

The browser regression suites and the original labelled React screenshots use synthetic API fixtures. A subsequent **33-check actual-browser journey** connected the production Dashboard bundle to the real Release API and disposable PostgreSQL without interception or injected authentication. It verified sign-in, tenant context, settings, a persisted vehicle, a complete 25 km trip, OMR 2.100 fuel cost, saved Arabic preference and a 360px RTL viewport. [Actual-browser report](../acceptance/real-dashboard.md).

Earlier hosted core validation passed **2,511 backend tests, 27 real HTTP checks, 264 Admin browser tests and 403 Dashboard browser tests**. [Delivery status](../DELIVERY-STATUS.md) retains the historical code commits and job URLs, including the unchanged backend source across that Admin catalog correction. Those runs predate the competitive extension. Actual target deployment, restore, SMTP and storage acceptance remain separate; the [release checklist](release-checklist.md) retains those operational gates and the publication decision.

## Static site verification

### Current copy and setup-guide refresh

The updated `index.html` and `docs.html` passed **8 fresh local Chromium layout cases**: two pages, Arabic/English, and **360/1440 CSS pixels**. All eight had no horizontal overflow; no browser errors or external page requests were observed. The [current machine-readable result](../acceptance/competitive-site.json) records the pages, languages, widths, directions and outcomes. This focused check does not repeat every theme, intermediate width, interaction or accessibility check from the earlier matrix.

### Earlier site baseline

The real files in `site/` were served by an isolated local HTTP server and rendered with Chromium 158.0.8127.0. The first run found horizontal overflow at a narrow width; CSS bounds and the guide's grid sizing were corrected before the passing run.

The passing matrix covered `index.html` and `docs.html`, Arabic/English, dark/light, and viewport widths **360, 768 and 1440 CSS pixels**: 24 layout cases. Those cases showed no horizontal page overflow, missing images or JavaScript exceptions. An additional 320-pixel check passed for both pages in both languages. The test observed no external network requests from these pages. Language/direction switching, theme switching, language-preserving local links, keyboard tab selection, audience selection and the mobile menu's Escape behavior were exercised. Reduced-motion emulation disabled the decorative route animation. HTML checks found no missing local links/assets/anchors, duplicate IDs or missing English translation keys. JavaScript passed a syntax check.

The earlier static-page screenshots in [previews](previews/README.md) show that reviewed page version. Its product panel is explicitly a synthetic interface illustration. These images are **not screenshots of a live Fleet API session**, nor do older captures demonstrate the newly added interface. Separately labelled actual-application captures keep their own evidence scope.

This is focused browser verification, not a complete WCAG certification, screen-reader audit or a cross-browser/device certification. Backend acceptance, actual deployment, mobile applications, integration services and production operations remain governed by the project's release evidence and [release checklist](release-checklist.md).

## Earlier independent implementation review

A separate read-only review of the earlier core's authorization, write coordination, readiness checks, imports and cost reporting found the following concrete issues. Findings were sent to the implementation owners; that review did not edit backend or Dashboard source. The root project's acceptance evidence remains the authority for passing integration tests.

| Finding | Reproduction / impact | Remediation observed or requested |
|---|---|---|
| Technical-state normalization before readiness guards | An update with `" ready "` could bypass the exact-string safety check before being persisted as `ready`; `" retired "` could similarly bypass the active-trip retirement check | `UpdateVehicleAsync` in [record services](../../src/Modules/Fleet/Modules.Fleet/Services/FleetService.Records.cs) now obtains the normalized state from `FleetRules.Choice` before either guard. The regression cases are included in the passing Fleet suite recorded above. |
| Repeated local midnight in financial date ranges | For `America/Havana` on 2026-11-01, midnight occurs twice. Choosing the later occurrence excludes a fuel entry at 04:30 UTC from its actual local date | `DateBoundaryUtc` in [report services](../../src/Modules/Fleet/Modules.Fleet/Services/FleetService.Reporting.cs) now chooses the earliest UTC occurrence using the larger ambiguous offset. A standalone .NET probe confirmed the original boundary error; the passing Fleet suite includes report regression cases for both repeated local times. |
| Organizational selectors using a different module's permission | A user with Fleet view/manage and the relevant Fleet unit scope, but without `Organizations.View`, received 403 in the unit selector even though creating a record with that unit ID was authorized | The backend now provides a Fleet-scoped `/fleet/units` lookup and operation-specific entity lookups. The reviewed Dashboard source uses `fleetUnits(permission)`, includes the current operation permission in entity lookups/cache keys, and keeps the optional unit field available across workspace modes. The frontend owner reported the focused Fleet-only-user regression passing; browser fixture evidence remains distinct from target-environment role acceptance. |
| Eligibility filtering after pagination | Filtering inactive drivers or completed work orders only after the first 50 results could show an empty list despite older eligible records | Driver `active` and work-order `open` / `in-progress` filters now run before pagination; the frontend owner reported the focused regression passing. |

Other reviewed safeguards include tenant query filters and composite references, serialized tenant writes, record revisions, server-side eligibility checks at scheduling/start, all-or-nothing import validation, scoped reporting, and a currency-change restriction once financial entries exist. These are source observations rather than a claim that every concurrency, security or production scenario has been certified.
