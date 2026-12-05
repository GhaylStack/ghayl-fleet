# Ghayl Fleet Dashboard

The operational React client for Ghayl Fleet, generated from GhaylStack v1.0.1 and connected to the tenant-scoped Fleet API. Production screens contain no seeded demonstration records or simulated successful operations.

## Run locally

```sh
npm ci
npm run dev
```

Vite serves the dashboard on `http://localhost:5174`. Start the API separately, and use `VITE_API_BASE_URL` when the API is not at the template's development URL (`https://localhost:7030`). Production reads `public/config.json`; an empty `apiBase` uses the same origin. Deploy behind HTTPS and supply a workspace and a user with the appropriate Fleet grants.

`demoMode` defaults to `false`. Synthetic accounts may be enabled explicitly in a disposable demonstration environment. A demo picker is not an authentication method for a production deployment.

## Routes and capabilities

| Route                  | Purpose                                                                                   |
| ---------------------- | ----------------------------------------------------------------------------------------- |
| `/` or `/fleet`        | Operational summary, attention list, recorded activity and permission-aware quick actions |
| `/fleet/vehicles`      | Search/filter/create/edit vehicles; CSV validation, atomic import and export              |
| `/fleet/vehicles/:id`  | Vehicle record with history tabs, quick actions and an authenticated QR link              |
| `/fleet/drivers`       | Driver/operator and licence records                                                       |
| `/fleet/trips`         | Request, approve, schedule, start, complete and cancel trips                              |
| `/fleet/work-orders`   | Open, start, complete and cancel maintenance work                                         |
| `/fleet/service-plans` | Preventive-service reminders by date, distance or engine hours                            |
| `/fleet/inspections`   | Explicit checklist results, failure notes and optional work-order creation                |
| `/fleet/fuel-entries`  | Liquid-fuel entries, meter readings and actual costs                                      |
| `/fleet/parts`         | Parts, stock movements and work-order allocations                                         |
| `/fleet/assignments`   | Time-bound handovers between organizational units                                         |
| `/fleet/reports`       | Recorded distance, fuel and maintenance costs for a date range                            |
| `/fleet/activity`      | Scoped operational history                                                                |
| `/fleet/settings`      | Personal/team/organization profile, regional units and operating controls                 |

The existing Ghayl identity, account security, organization, files and support foundation remains available. The navigation prioritizes Fleet operations.

## Permissions and data integrity

Every Fleet view requires `Permissions.Fleet.View`. Mutations additionally require the corresponding capability:

- `Manage`: vehicle and driver records, handovers and vehicle import.
- `Dispatch`: trip scheduling/state changes and fuel entries.
- `Maintain`: maintenance, inspections, service plans, parts and stock movements.
- `Approve`: approval of a pending trip.
- `Settings`: workspace preferences.

UI gates improve usability; the API remains authoritative. Form submissions carry the current revision where required. A 409 or 403 leaves the user's input in place, and the UI shows the server's localized Fleet error. Records and query keys remain scoped to the authenticated workspace.

Lookup requests use the permission of the current operation. Organizational units come from `/api/v1/fleet/units`, so a Fleet-scoped member does not need broader `Organizations.View` access. Eligible driver/work-order filtering happens before server pagination.

The authoritative contract is [`src/Modules/Fleet/API-CONTRACT.md`](../../src/Modules/Fleet/API-CONTRACT.md).

## Regional behavior and honest limits

Arabic and English have complete Fleet catalogs. Layout supports RTL, light/dark themes and phone widths. Legacy Portuguese catalog support remains opt-in and hidden by default; Fleet falls back to English there.

The API stores kilometres and litres. Display/input conversions support miles and US gallons, rounding converted measurements to the API's three-decimal precision. Other numeric inputs are preserved for server validation. Date-time forms use the workspace's IANA time zone, including daylight-saving offsets; nonexistent local times are rejected. Report CSV headings identify their canonical units and currency.

Electric vehicles can use asset, trip, inspection and maintenance workflows. The fuel log covers liquid fuel; charging sessions and kWh costs are not implemented. AI assistance and live tracking are explicitly shown as not connected. Reports use recorded entries and completed trips, without invented estimates.

A failed inspection requires an explanation for every failed check. A blocking failure must create a work order. Closing blocking maintenance requires an explicit safety confirmation. Availability, document validity, odometer ordering, stock balance, scope and booking conflicts are validated by the API.

## Verification

```sh
npm run lint
npm run build
npx playwright install --with-deps chromium
npm run test:e2e
```

The committed Playwright configuration uses the standard Playwright browser. There is no environment-specific executable path in the production project.

`tests/fleet` covers authenticated writes, trip transitions/conflicts, blocking inspection failures, unit/time conversion, CSV validation-before-import, read/write permission boundaries, scoped lookups, inventory allocation, Arabic RTL/mobile rendering and QR routes. Data-boundary tests check quoted CSV, formula neutralization, daylight-saving boundaries and complete Arabic/English translation keys.

`tests/fleet/visual.spec.ts` captures the actual React interface using explicitly labelled synthetic data. Those captures demonstrate interface behavior, not a live customer deployment or a connected GPS/AI service.
