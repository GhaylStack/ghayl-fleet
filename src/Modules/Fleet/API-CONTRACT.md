# Fleet API contract

**v1.1.0 · العقد الحالي** — تشمل تكلفة المركبة الوقود والشحن والصيانة والمصروفات الإضافية. تعمل مطابقة ملفات الوقود المحلية دون حساب مزوّد. يتطلب تقدير المسار تفعيل بيانات طرق مطرح. يخضع الوصول إلى القراءات وموجز الصيانة لإعدادات المشغّل وصلاحيات المستخدم. راجع [دليل التكاملات](../../../docs/integrations/README.md).

Base: `/api/v1/fleet`. Existing bearer authentication and the resolved tenant are mandatory. Bodies and responses use camelCase JSON. No tenant id is accepted from a body. Dates are ISO `YYYY-MM-DD`; timestamps include UTC offset. Canonical measurements are kilometres, litres, kilowatt-hours and engine hours; currency belongs to the workspace.

Exact C# DTOs/inputs: [core contracts](Modules.Fleet.Contracts/FleetContracts.cs), [finance and warranty contracts](Modules.Fleet.Contracts/FleetFinanceContracts.cs), and [recurring maintenance contracts](Modules.Fleet.Contracts/FleetAutomationContracts.cs). These files are the source of truth for the UI.

## Authorization

`Permissions.Fleet.View`, `.Manage`, `.Dispatch`, `.Maintain`, `.Approve`, `.Settings`. The prefix is always `Permissions.Fleet.`. Organization scope is applied when `unitId` is set; unassigned records are workspace-level records. Tenant isolation always applies.

## Reads

`GET /summary` → FleetSummaryDto. `GET /settings` → FleetSettingsDto.

`GET /units?permission=Permissions.Fleet.Manage` → array of FleetUnitDto `{id,name,arabicName}` scoped to the requested operation. Accepted permissions are View, Manage, Dispatch, Maintain and Approve with the `Permissions.Fleet.` prefix. This lookup requires Fleet.View and the requested operation permission, without requiring Organizations.View.

The following collections return `{ items, totalCount, page, pageSize }`; query parameters `page` (default 1), `pageSize` (default 50, maximum 200), `search` (optional):

Additional server-side filters: `vehicleId` on trips, work-orders, inspections, fuel-entries, service-plans and assignments; `status` on trips and work-orders; `technicalStatus` on vehicles.
Driver `status=active|inactive` filters the active flag before pagination. Work-order `status=active` includes both open and in-progress orders for stock/maintenance lookups; other work-order status values are matched exactly.

Follow an alert with an optional `alertId=<record-guid>` on `GET /drivers`, `GET /parts` or `GET /service-plans`. It narrows the authorized query to that record before paging. Other filters still apply.

Vehicle, driver, part and work-order lists also accept `permission=Permissions.Fleet.Dispatch` (or Manage/Maintain/Approve/View) to populate operation-specific lookups. This requires the requested permission and applies its organizational grants before pagination; omission retains the normal View scope. The endpoint still requires Fleet.View. Use `permission=Permissions.Fleet.Maintain` for a warranty's part/vehicle picker and `permission=Permissions.Fleet.Manage` for an expense's vehicle picker.

| Collection | Response item | Supported write |
|---|---|---|
| `/vehicles` | FleetVehicleDto | POST SaveFleetVehicleRequest; PUT `/{id}` with revision |
| `/drivers` | FleetDriverDto | POST SaveFleetDriverRequest; PUT `/{id}` with revision |
| `/trips` | FleetTripDto | POST CreateFleetTripRequest |
| `/work-orders` | FleetWorkOrderDto | POST CreateFleetWorkOrderRequest |
| `/inspections` | FleetInspectionDto | POST CreateFleetInspectionRequest |
| `/fuel-entries` | FleetFuelEntryDto | POST CreateFleetFuelEntryRequest |
| `/parts` | FleetPartDto | POST SaveFleetPartRequest; PUT `/{id}` with revision |
| `/service-plans` | FleetServicePlanDto | POST CreateFleetServicePlanRequest |
| `/assignments` | FleetAssignmentDto | POST CreateFleetAssignmentRequest |
| `/expenses` | FleetExpenseDto | POST SaveFleetExpenseRequest; PUT `/{id}` with revision |
| `/warranties` | FleetWarrantyDto | POST SaveFleetWarrantyRequest; PUT `/{id}` with revision |
| `/maintenance-rules` | FleetMaintenanceRuleDto | POST SaveFleetMaintenanceRuleRequest; PUT `/{id}` with revision |
| `/activity` | FleetActivityDto | Read-only |

Mutations return the resulting DTO. A revision mismatch or a conflicting booking returns HTTP 409; invalid fields return 400; unavailable or out-of-scope records return 404; missing permission returns 403. The existing ProblemDetails/error response mechanism applies.

`GET /vehicles/{id}`, `/expenses/{id}`, `/warranties/{id}` and `/maintenance-rules/{id}` return their respective DTOs. `GET /parts/{id}/movements` returns a page of FleetStockMovementDto. `GET /reports?from=YYYY-MM-DD&to=YYYY-MM-DD` retains the core FleetReportDto fuel/maintenance report. `GET /cost-summary` provides the additional-expense breakdown described below. `GET /exports/vehicles.csv` downloads scoped records with spreadsheet-formula escaping.

## Commands

| Method / route | Body | Result |
|---|---|---|
| POST `/trips/{id}/approve` | FleetDecisionRequest | Trip |
| POST `/trips/{id}/schedule` | ScheduleFleetTripRequest | Trip |
| POST `/trips/{id}/start` | StartFleetTripRequest | Trip |
| POST `/trips/{id}/complete` | CompleteFleetTripRequest | Trip |
| POST `/trips/{id}/cancel` | FleetDecisionRequest | Trip |
| POST `/work-orders/{id}/start` | FleetDecisionRequest | Work order |
| POST `/work-orders/{id}/complete` | CompleteFleetWorkOrderRequest | Work order |
| POST `/work-orders/{id}/cancel` | FleetDecisionRequest | Work order |
| POST `/parts/{id}/movements` | CreateFleetStockMovementRequest | Part |
| POST `/service-plans/{id}/complete` | FleetDecisionRequest | Service plan |
| POST `/maintenance-rules/{id}/pause` | FleetDecisionRequest | Maintenance rule |
| POST `/maintenance-rules/{id}/resume` | FleetDecisionRequest | Maintenance rule |
| POST `/maintenance-rules/run-due` | RunFleetMaintenanceRulesRequest (`vehicleId` optional) | Evaluated/created/skipped counts and workOrderIds |
| POST `/assignments/{id}/return` | FleetDecisionRequest | Assignment |
| PUT `/settings` | SaveFleetSettingsRequest | Settings |
| POST `/vehicles/import` | ImportFleetVehiclesRequest | FleetImportResult |

## Enumerations

- mode: `personal`, `team`, `organization`.
- technicalStatus: `ready`, `out-of-service`, `maintenance`, `retired`.
- kind: `car`, `van`, `truck`, `bus`, `motorcycle`, `equipment`, `other`.
- ownership: `owned`, `leased`, `rented`.
- vehicle fuelType: `petrol`, `diesel`, `electric`, `hybrid`, `other`.
- liquid-fuel-entry fuelType: `petrol`, `diesel`, `hybrid`, `other`. Electric vehicles cannot receive liquid-fuel entries.
- trip status: `pending-approval`, `approved`, `scheduled`, `in-progress`, `completed`, `cancelled`.
- work-order status: `open`, `in-progress`, `completed`, `cancelled`; priority `low`, `normal`, `high`, `critical`.
- inspection item result: `pass`, `fail`, `not-applicable`; aggregate inspection result `pass` or `fail`.
- stock movement type: `receipt`, `issue`, `return`, `adjustment`; quantity positive except signed adjustment.
- additional expense category: `insurance`, `registration`, `tolls`, `parking`, `lease`, `acquisition`, `other`.
- warranty scope: `vehicle`, `part`; computed status: `scheduled`, `active`, `expiring`, `expired`.
- maintenance-rule list status: `enabled`, `paused`, `due`; due reasons: `date`, `odometer`, `engine-hours`.

No API fills a workspace with demo records automatically. Empty states are real empty states. New workspaces default to team mode with optional approval and optional driver assignment; settings can be changed by an authorized workspace administrator.

## Operational constraints and localization

All business errors use the existing localized ProblemDetails `detail` plus stable `code`. Send `Accept-Language: ar` for Arabic or `en` for English. Important codes: `Fleet.StaleRevision`, `Fleet.ScheduleConflict`, `Fleet.VehicleNotReady`, `Fleet.VehicleSafetyBlocked`, `Fleet.DocumentsExpired`, `Fleet.DriverUnavailable`, `Fleet.InsufficientStock`, `Fleet.OdometerDecrease`, `Fleet.EngineHoursDecrease`, `Fleet.InvalidState`, `Fleet.AssignmentDoesNotCoverTrip`, `Fleet.BlockingDefectRequiresWorkOrder`. The full English/Arabic catalogs live in `Modules.Fleet/Localization/FleetResources*.resx`.

Manage covers vehicles, drivers, assignments, imports, additional expenses, charging and fuel-card reconciliation. Dispatch covers trips and liquid fuel entries. Maintain covers work orders, inspections, service plans, recurring maintenance rules, warranties, parts and stock. Approve is required for trip approval and Settings for workspace settings. Ordinary list reads require View. Specialized operations below specify their own grants. Expense creation and correction use the vehicle owner's Manage scope; a temporary assignment does not grant financial-edit authority.

Display preferences accept `km`/`mi` and `litre`/`gallon` (US gallon). Inputs remain canonical kilometres/litres and support up to three decimal places. Record liquid fuel and electric charging separately. Charging records use kWh and an explicit session cost. A failed inspection that blocks operation must create a work order, whose completion requires a safety check. Currency cannot change after financial records exist. Work-order actual cost is the total supplied on completion, including any parts; inventory movement costs are retained separately and are not added again to reports.

Reports use inclusive dates in the workspace time zone and actual trip/work-order completion timestamps. Readiness combines technical state and document validity; availability separately excludes current reservations and active trips. Alert titles contain record labels; translate `kind` (`registration`, `insurance`, `licence`, `service`, `stock`) in the UI. Activity action/entityType codes are stable; `summary` contains the record label or reference, so the client composes translated action text without server-generated English sentences.

## Electric charging

`GET /charging-events`, `GET /charging-events/{id}` and `GET /charging-events/{id}/revisions` require View. Use Manage for `POST /charging-events` and `PUT /charging-events/{id}`. For an electric or hybrid vehicle send `vehicleId`, a unique `transactionId`, offset-bearing `startedOnUtc` and `endedOnUtc`, `energyKwh`, `totalCost` (zero for free charging), workspace `currency` and optional `location`. Use a positive duration ending no later than the current time. For correction supply `expectedRevision` and `reason` in place of the vehicle and transaction IDs. The original remains in history.

`POST /charging-events/import/validate` and `POST /charging-events/import` take `{rows}` with 1–100 distinct transactions and a 128 KiB body limit. Confirmation rechecks the rows. Reusing a transaction ID with conflicting details fails. See [charging contracts](Modules.Fleet.Contracts/FleetChargingContracts.cs).

## Local fuel-card reconciliation

The registered `/fuel-cards` group accepts POST requests from an authenticated, non-impersonated manager. Use JSON bodies without query strings. Every operation checks current Manage authority and vehicle scope. Responses use `no-store`.

1. Map the local CSV in Fuel entries. Send the mapped rows to `/validate` then confirm with `/import`. Duplicate transaction references are checked within the tenant.
2. Use `/pending` or `/reviewed` for an authorized vehicle, then `/review` to inspect candidate links and current revisions. An ambiguous match requires a decision.
3. Submit `/decisions` to match, reject or undo. `/history` preserves the decision sequence. Only the existing fuel entry contributes to costs.

See [payloads, decision rules and aggregate CSV limits](FUEL-CARD-HTTP.md). Local reconciliation is independent of any provider feed. Exclude transaction bodies, secrets and private references from logs.

## Additional expense ledger

`POST /expenses` and `PUT /expenses/{id}` accept:

| Field | Meaning and validation |
| --- | --- |
| `vehicleId` | Required vehicle within the caller's owner-level Manage scope; the server derives organizational ownership |
| `category` | One of the seven additional categories above; fuel and work-order categories are rejected |
| `incurredOn` | Required calendar date within 1900–2200 and no later than the current workspace-local day |
| `amount` | Final recorded expense total, positive, at most 1,000,000,000 and three decimal places |
| `currency` | Three-letter code matching workspace settings; normalized to uppercase |
| `vendor`, `reference`, `notes` | Optional text, at most 200, 120 and 2,000 characters respectively |
| `revision` | Required current revision for an update; omit when creating |

The DTO adds `id`, derived `unitId`, `revision` and `createdOnUtc`. An edit produces an activity record and checks the original record's owner scope as well as the target vehicle. Amounts are recorded totals; the API does not calculate tax, depreciation or exchange rates. Workspace currency becomes locked when an expense exists, using the same serialized tenant transaction as the other financial entries.

`GET /expenses` accepts `page`, `pageSize`, `search`, `vehicleId`, `unitId`, `category`, `from` and `to`. Date filters are inclusive and may be open-ended. The unit filter follows the vehicle's current owning unit; normal tenant/resource visibility still applies before pagination. Search covers category, vendor, reference and notes with literal wildcard escaping.

Important error codes include `Fleet.ExpenseCurrencyMismatch`, `Fleet.ExpenseDateInvalid`, `Fleet.ExpenseFilterDatesInvalid`, `Fleet.CurrencyLocked` and `Fleet.StaleRevision`.

## Recorded cost summary

`GET /cost-summary?from=YYYY-MM-DD&to=YYYY-MM-DD&vehicleId=...&unitId=...` returns `FleetCostSummaryDto`:

- `from`, `to`, `currency`, `completedTrips`, `distanceKm`.
- `fuelCost`, `chargingCost`, `chargingEnergyKwh`, `maintenanceCost`, `additionalExpenseCost`, `totalCost`, nullable `costPerKm`.
- `categories`: the seven additional-expense categories with their amounts, including zero amounts.
- `vehicles`: scoped vehicle identity and owning unit, completed-trip count/distance, the same cost components, total and nullable cost per kilometre.

The default period is the current workspace-local month through today. An explicit interval is inclusive, ordered and at most 367 days. `vehicleId` and `unitId` narrow accessible vehicles; they do not expand access. Fuel uses its recorded fill timestamp, charging uses `endedOnUtc`, completed work orders use actual completion time, and expenses use `incurredOn`. The unit filter follows current vehicle ownership. Distance comes from completed trips visible within the caller's scope and their recorded start/end odometers.

`totalCost = fuelCost + chargingCost + maintenanceCost + additionalExpenseCost`. Open/cancelled work orders, estimates, stock receipts and stock issues are excluded from that sum. A completed work order's final actual total already includes its parts. `costPerKm` is rounded to three decimal places and is `null` when there is no recorded distance. Only recorded costs and journeys count. The calculation excludes estimated depreciation and unrecorded mileage. A conflicting recorded expense currency returns `Fleet.ExpenseLedgerCurrencyMismatch` instead of silently converting or combining currencies.

`POST /cost-summary/sources` traces a total to individual entries. It requires current owner View scope and rejects impersonation. A temporary assignment alone cannot unlock owner history. Send `{vehicleId, from, to, source, page}` using the same inclusive workspace dates, `source` of `fuel`, `charging`, `maintenance` or `expenses` and a one-based page. The response `{items, hasMore}` contains up to 20 entries, newest first. Each carries `id`, `amount`, `currency`, `occurredOnUtc` or `incurredOn`, and applicable `litres`, `energyKwh` or `category`. Responses use `no-store`.

## Warranty records and warnings

`POST /warranties` and `PUT /warranties/{id}` accept `scope`, `provider`, `title`, `startsOn`, optional `expiresOn`, optional `odometerLimitKm`, resource identifiers, optional `policyReference`/`coverageNotes`, `warningKm` (default 1,000 canonical km) and the current `revision` on edits.

- `scope=vehicle` requires `vehicleId` and excludes `partId`.
- `scope=part` requires `partId`; an optional vehicle associates the record with a particular vehicle. Both resources must be accessible and belong to the same organizational scope.
- At least one expiry date or odometer limit is required. A positive odometer limit requires a vehicle so it can be compared with a real recorded reading.
- Dates are within 1900–2200, and expiry cannot precede the start. Expiry remains valid through the whole workspace-local expiry date. `warningKm` is nonnegative; numeric bounds support three decimal places.
- Provider/title are required up to 200 characters. Policy reference and coverage notes allow 120 and 2,000 characters. Coverage notes preserve the user's policy description; they do not determine legal or provider coverage.

The DTO includes resource IDs, optional `partSku`/`partName`, derived `unitId`, revisions, current vehicle odometer, nullable remaining days/km, computed `status` and warning codes:

| Status | Rule |
| --- | --- |
| `expired` | Expiry is before today or the recorded odometer has reached/exceeded the limit |
| `scheduled` | No bound is exhausted and the start date is still in the future |
| `expiring` | Started and within workspace `dueSoonDays` or `warningKm` of a recorded bound |
| `active` | Started, within recorded bounds and outside those warning windows |

Warnings are `date-expired`, `odometer-limit-reached`, `date-expiring` and `odometer-near-limit`. Remaining values may be negative after a bound is exceeded. Status changes as dates/readings change without rewriting the policy record. None of these statuses confirms that a repair or part is automatically covered by the provider.

`GET /warranties` accepts `page`, `pageSize`, `search`, `vehicleId`, `partId`, `unitId`, `scope` and `status`. Status is filtered on the server before pagination. Attached part warranties require visibility of both their part and their vehicle. Stable errors include `Fleet.WarrantyTargetRequired`, `Fleet.WarrantyScopeMismatch`, `Fleet.WarrantyDatesInvalid`, `Fleet.WarrantyLimitRequired` and `Fleet.WarrantyVehicleRequired`.

## Recurring maintenance rules

The separate `/maintenance-rules` resource creates real work orders when a configured threshold is reached. Its request contains `vehicleId`, `name`, optional positive `intervalDays`/`intervalKm`/`intervalEngineHours`, corresponding optional initial `nextDue...` values, `priority`, `blocksOperation`, `enabled` and an update `revision`.

At least one interval is required. Initial thresholds require their matching interval. If an initial threshold is omitted, it is computed from today's workspace-local date or the vehicle's current readings plus the interval. Later edits preserve an existing threshold when that interval is unchanged. A rule cannot be moved to another vehicle.

Reads support `vehicleId`, `activeWorkOrderId`, `search`, pagination and `status=enabled|paused|due`. The DTO includes the active work order ID/reference, generated occurrence count, last completion date/readings and current due reasons.

The registered background schedule is every five minutes when the job infrastructure is configured/running. It processes active, unexpired tenants using an explicit tenant scope. Manual `POST /maintenance-rules/run-due` uses the caller's Maintain scope and optionally one vehicle. Each path takes the same tenant transaction lock; database uniqueness also protects one open occurrence per rule. Repeated processing skips an existing open/in-progress work order. Retired vehicles are skipped.

Completing a generated work order advances the next date/km/hour thresholds from actual completion and recorded readings. Supply `engineHours` on `CompleteFleetWorkOrderRequest` for rules with an engine-hour interval; decreasing readings are rejected. Completion retains existing safety and revision checks. Pausing stops future generation and preserves an active order. Cancelling an order does not pause its rule: if still enabled and due, a later run can create its replacement. The engine does not backfill multiple missed cycles, operate the workshop or infer readings from telemetry.

The implementation and current verification boundaries are recorded in [Delivery status](../../../docs/DELIVERY-STATUS.md); this contract does not assert that every deployment or browser journey has already passed acceptance.

## Maintenance evidence and optional brief

`GET /maintenance-rules/{id}/outlook` returns [evidence, method, status and a nullable odometer projection](Modules.Fleet.Contracts/FleetMaintenanceOutlookContracts.cs). The projection estimates when a threshold may be reached from visible completed records. It makes no claim about failure probability. Scheduling continues independently.

`POST /maintenance-rules/{id}/brief` takes no body and rejects impersonation. Both operations require View, recheck source access and revisions, and return `no-store`. The optional local chat-completions adapter requires `FleetAI:Model`, an exact tenant in `FleetAI:Tenants` and `FleetAI:LoopbackPort`. It receives up to 20 observations with index, kind, time and odometer. It may select up to three distinct indices. Fleet resolves each selection to a verified trip or service record. The response `{status, sources}` uses `ok`, `disabled`, `insufficient` or `unavailable`. Only `ok` carries sources. No generated prose is displayed.

## Trip driving estimate

`GET /trips/route-coverage` reports `{enabled, dataset}` for the current Dispatch user. This describes deployment policy, independent of provider health. The registered [local OSRM deployment](../../../docs/integrations/routing.md) defaults to disabled. It covers only the reviewed Mutrah extract `mutrah-20261209` for explicitly approved tenants. Manual planning remains available.

`POST /trips/{id}/route-preview` requires current Dispatch, excludes impersonation and accepts a JSON body up to 8192 bytes without query parameters. Supply `tripRevision`, `vehicleId`, `vehicleRevision` and 2–20 ordered `stops` with decimal `latitude` and `longitude`. The dashboard submits only on request. The trip must still be in its planning window and either approved without a vehicle or scheduled with the selected vehicle. The server checks both owners, vehicle readiness, revisions and regional approval before releasing the result.

Only `ok` returns `distanceMetres`, `durationSeconds`, dataset revision and attribution. Treat `no-route`, `invalid-stops` and `unavailable` as missing estimates. Both routes use sensitive audit metadata and `no-store`. Exclude bodies and provider paths from logging and replay. The preview preserves stop order and leaves the booking unchanged. Live traffic and navigation are outside this estimate.

## Operator-approved device access

`POST /devices/{vehicleId}/{operation}` supports `status`, `connect`, `refresh` and `disconnect` for a current owner manager with workspace Settings and unrestricted organization scope. Impersonation is forbidden. The operator supplies the server-side profile and independent position or diagnostics grants. Missing approval disables the corresponding path. See [binding IDs, query bounds and response states](DEVICE-MAPPINGS.md), [read-only imports](DIAGNOSTIC-IMPORT.md) and [driver sample coverage](DRIVER-EVIDENCE.md).
