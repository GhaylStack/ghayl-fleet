# Fleet API contract

Base: `/api/v1/fleet`. Existing bearer authentication and the resolved tenant are mandatory. Bodies and responses use camelCase JSON. No tenant id is accepted from a body. Dates are ISO `YYYY-MM-DD`; timestamps include UTC offset. Canonical measurements are kilometres, litres and engine hours; currency belongs to the workspace.

Exact C# DTOs/inputs: `Modules.Fleet.Contracts/FleetContracts.cs`. This file is the source of truth for the UI.

## Authorization

`Permissions.Fleet.View`, `.Manage`, `.Dispatch`, `.Maintain`, `.Approve`, `.Settings`. The prefix is always `Permissions.Fleet.`. Organization scope is applied when `unitId` is set; unassigned records are workspace-level records. Tenant isolation always applies.

## Reads

`GET /summary` → FleetSummaryDto. `GET /settings` → FleetSettingsDto.

`GET /units?permission=Permissions.Fleet.Manage` → array of FleetUnitDto `{id,name,arabicName}` scoped to the requested operation. Accepted permissions are View, Manage, Dispatch, Maintain and Approve with the `Permissions.Fleet.` prefix. This lookup requires Fleet.View and the requested operation permission, without requiring Organizations.View.

The following collections return `{ items, totalCount, page, pageSize }`; query parameters `page` (default 1), `pageSize` (default 50, maximum 200), `search` (optional):

Additional server-side filters: `vehicleId` on trips, work-orders, inspections, fuel-entries, service-plans and assignments; `status` on trips and work-orders; `technicalStatus` on vehicles.
Driver `status=active|inactive` filters the active flag before pagination. Work-order `status=active` includes both open and in-progress orders for stock/maintenance lookups; other work-order status values are matched exactly.

Vehicle, driver and work-order lists also accept `permission=Permissions.Fleet.Dispatch` (or Manage/Maintain/Approve/View) to populate operation-specific lookups. This requires the requested permission and applies its organizational grants; omission retains the normal View scope. The endpoint still requires Fleet.View.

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
| `/activity` | FleetActivityDto | Read-only |

Mutations return the resulting DTO. A revision mismatch or a conflicting booking returns HTTP 409; invalid fields return 400; unavailable or out-of-scope records return 404; missing permission returns 403. The existing ProblemDetails/error response mechanism applies.

`GET /vehicles/{id}` returns one vehicle. `GET /parts/{id}/movements` returns a page of FleetStockMovementDto. `GET /reports?from=YYYY-MM-DD&to=YYYY-MM-DD` returns FleetReportDto. `GET /exports/vehicles.csv` downloads scoped records with spreadsheet-formula escaping.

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

No API fills a workspace with demo records automatically. Empty states are real empty states. New workspaces default to team mode with optional approval and optional driver assignment; settings can be changed by an authorized workspace administrator.

## Operational constraints and localization

All business errors use the existing localized ProblemDetails `detail` plus stable `code`. Send `Accept-Language: ar` for Arabic or `en` for English. Important codes: `Fleet.StaleRevision`, `Fleet.ScheduleConflict`, `Fleet.VehicleNotReady`, `Fleet.VehicleSafetyBlocked`, `Fleet.DocumentsExpired`, `Fleet.DriverUnavailable`, `Fleet.InsufficientStock`, `Fleet.OdometerDecrease`, `Fleet.EngineHoursDecrease`, `Fleet.InvalidState`, `Fleet.AssignmentDoesNotCoverTrip`, `Fleet.BlockingDefectRequiresWorkOrder`. The full English/Arabic catalogs live in `Modules.Fleet/Localization/FleetResources*.resx`.

Write permissions: Manage for vehicles, drivers, assignments and imports; Dispatch for trips and fuel; Maintain for work orders, inspections, service plans, parts and stock; Approve for trip approval; Settings for workspace settings. All reads require View.

Display preferences accept `km`/`mi` and `litre`/`gallon` (US gallon). Inputs remain canonical kilometres/litres and support up to three decimal places. Fuel entries represent liquid fuel; EV charging telemetry is not implemented. A failed inspection that blocks operation must create a work order, whose completion requires a safety check. Currency cannot change after financial records exist. Work-order actual cost is the total supplied on completion, including any parts; inventory movement costs are retained separately and are not added again to reports.

Reports use inclusive dates in the workspace time zone and actual trip/work-order completion timestamps. Readiness combines technical state and document validity; availability separately excludes current reservations and active trips. Alert titles contain record labels; translate `kind` (`registration`, `insurance`, `licence`, `service`, `stock`) in the UI. Activity action/entityType codes are stable; `summary` contains the record label or reference, so the client composes translated action text without server-generated English sentences.
