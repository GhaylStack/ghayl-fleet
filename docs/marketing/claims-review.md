# Product claims review

**Reviewed: 2026-12-05. Scope: private release preparation.** This review compares the landing-page language with the implemented Dashboard source, API contract and Fleet service code. It is separate from the root project's backend integration and release acceptance tests.

## Findings and corrections

| Topic | Source evidence reviewed | Result / action |
|---|---|---|
| AI and live tracking | Dashboard settings explicitly state that AI assistance and live tracking are not connected; Fleet API is operational-record based | Keep AI as a planned optional integration and telematics as not connected. The reviewed English and Arabic catalogs use the neutral “Optional integrations” / “تكاملات اختيارية” title. |
| Vehicle identifiers | `Vehicle` / `FleetVehicleDto` define code and registration; no VIN field exists in the reviewed contract | Removed a VIN reference from the site setup guide. Copy now asks users to check code and registration. |
| GhaylStack foundation | `FleetAccess` consumes identity permissions and organizational participants/scopes | Narrowed site wording to identity, permissions and organizational scopes. It no longer implies direct Fleet workflows for files or notifications. |
| CSV import | Client parses an expected-column CSV, previews rows, calls validate-only, then explicitly imports; server returns row errors and validates the batch again | Say “review and validate before import.” Do not claim a drag-and-drop column-mapping UI, saved mappings, rollback or bulk updates. |
| QR | Client generates the current application origin plus the vehicle route; the route is inside `ProtectedRoute`; server checks tenant and scope | Describe an authenticated record shortcut. Do not call it a public vehicle passport or native scanner. |
| Reports | Report contract exposes recorded fuel, completed work-order costs and completed-trip distance; UI states missing entries are not estimates | Describe recorded operational costs and distance. Do not claim complete ownership costs, accounting, depreciation, forecasts or live sensor totals. |
| Maintenance | Date, odometer and engine-hour thresholds are implemented. Completing a service plan marks it complete | Advertise due thresholds and completion. Do not imply automatically recurring work orders. |
| Failed inspections | Failure results can create a linked work order; a blocking failure requires one; blocking work-order completion requires safety confirmation | Describe explicit follow-up and readiness review. Do not imply regulatory certification, AI photo validation or that any completed work certifies a vehicle. |
| Fuel | `CreateFuelEntryAsync` permits only liquid-fuel request types and rejects an electric vehicle with the localized `Fleet.ElectricFuelInvalid` error. The Dashboard fuel-type selector excludes `electric` | “Fuel log” is accurate. The site guide explicitly states that electric vehicles can use records/tasks/maintenance while charging sessions in kWh are unsupported. Do not advertise EV charging-session accounting or battery diagnostics. |
| Personal/team/organization modes | Settings persist mode, approval requirement and driver-assignment requirement separately | Tell users to review the working rules after choosing a mode. Do not imply that a mode itself creates an entire organizational workflow. |
| Fuel quick action | A vehicle detail action used a different permission from the resource/API during review | Raised with the frontend owner; owner confirmed all fuel quick actions now use `Dispatch`. This review did not modify frontend files. |

## Evidence references

- [Fleet API contract](../../src/Modules/Fleet/API-CONTRACT.md) and [C# DTOs](../../src/Modules/Fleet/Modules.Fleet.Contracts/FleetContracts.cs)
- [Dashboard API adapter](../../clients/dashboard/src/api/fleet.ts)
- [Dashboard settings](../../clients/dashboard/src/pages/fleet/settings.tsx), [vehicle record and QR](../../clients/dashboard/src/pages/fleet/vehicle.tsx), and [protected routes](../../clients/dashboard/src/routes.tsx)
- [CSV parser](../../clients/dashboard/src/pages/fleet/csv.ts) and [review/import dialog](../../clients/dashboard/src/pages/fleet/import-dialog.tsx)
- [Reporting service](../../src/Modules/Fleet/Modules.Fleet/Services/FleetService.Reporting.cs)
- [Maintenance service](../../src/Modules/Fleet/Modules.Fleet/Services/FleetService.Maintenance.cs)
- [Resources service](../../src/Modules/Fleet/Modules.Fleet/Services/FleetService.Resources.cs)
- [Access control service](../../src/Modules/Fleet/Modules.Fleet/Services/FleetAccess.cs)

These are source-level observations. They establish what code and text were present during review; they do not substitute for calling the deployed API with real users and permissions.

## Static site verification

The real files in `site/` were served by an isolated local HTTP server and rendered with Chromium 158.0.8127.0. The first run found horizontal overflow at a narrow width; CSS bounds and the guide's grid sizing were corrected before the passing run.

The passing matrix covered `index.html` and `docs.html`, Arabic/English, dark/light, and viewport widths **360, 768 and 1440 CSS pixels**: 24 layout cases. Those cases showed no horizontal page overflow, missing images or JavaScript exceptions. An additional 320-pixel check passed for both pages in both languages. The test observed no external network requests from these pages. Language/direction switching, theme switching, language-preserving local links, keyboard tab selection, audience selection and the mobile menu's Escape behavior were exercised. Reduced-motion emulation disabled the decorative route animation. HTML checks found no missing local links/assets/anchors, duplicate IDs or missing English translation keys. JavaScript passed a syntax check.

The checked screenshots in [previews](previews/README.md) show the actual static page. Its product panel is explicitly a synthetic interface illustration. These images are **not screenshots of a live Fleet API session**.

This is focused browser verification, not a complete WCAG certification, screen-reader audit or a cross-browser/device certification. Backend acceptance, actual deployment, mobile applications, integration services and production operations remain governed by the project's release evidence and [release checklist](release-checklist.md).

## Independent implementation review

A separate read-only review of Fleet authorization, write coordination, readiness checks, imports and cost reporting found the following concrete issues. Findings were sent to the implementation owners; this review did not edit backend or Dashboard source. The root project's final acceptance evidence remains the authority for passing integration tests.

| Finding | Reproduction / impact | Remediation observed or requested |
|---|---|---|
| Technical-state normalization before readiness guards | An update with `" ready "` could bypass the exact-string safety check before being persisted as `ready`; `" retired "` could similarly bypass the active-trip retirement check | `UpdateVehicleAsync` in [record services](../../src/Modules/Fleet/Modules.Fleet/Services/FleetService.Records.cs) now obtains the normalized state from `FleetRules.Choice` before either guard. The backend owner added regression cases. |
| Repeated local midnight in financial date ranges | For `America/Havana` on 2026-11-01, midnight occurs twice. Choosing the later occurrence excludes a fuel entry at 04:30 UTC from its actual local date | `DateBoundaryUtc` in [report services](../../src/Modules/Fleet/Modules.Fleet/Services/FleetService.Reporting.cs) now chooses the earliest UTC occurrence using the larger ambiguous offset. A standalone .NET probe confirmed the original boundary error; the backend owner added report regression cases for both repeated local times. |
| Organizational selectors using a different module's permission | A user with Fleet view/manage and the relevant Fleet unit scope, but without `Organizations.View`, received 403 in the unit selector even though creating a record with that unit ID was authorized | The backend now provides a Fleet-scoped `/fleet/units` lookup and operation-specific entity lookups. The reviewed Dashboard source uses `fleetUnits(permission)`, includes the current operation permission in entity lookups/cache keys, and keeps the optional unit field available across workspace modes. Verify the complete flow with a Fleet-only user before release. |

Other reviewed safeguards include tenant query filters and composite references, serialized tenant writes, record revisions, server-side eligibility checks at scheduling/start, all-or-nothing import validation, scoped reporting, and a currency-change restriction once financial entries exist. These are source observations rather than a claim that every concurrency, security or production scenario has been certified.
