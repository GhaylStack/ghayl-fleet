# Recurring preventive maintenance

Implemented contract, 2026-12-05. This feature extends the existing work-order workflow; the existing `service-plans` remain one-time reminders.

## API

All routes use `/api/v1/fleet`, authenticated tenant context, and the existing organization/temporary-assignment vehicle scope. Reads require `Permissions.Fleet.View`; writes and manual scans require `Permissions.Fleet.Maintain`.

| Method | Route | Request / result |
| --- | --- | --- |
| GET | `/maintenance-rules` | `FleetListQuery` → `FleetPage<FleetMaintenanceRuleDto>` |
| GET | `/maintenance-rules/{id}` | `FleetMaintenanceRuleDto` |
| POST | `/maintenance-rules` | `SaveFleetMaintenanceRuleRequest` → saved DTO |
| PUT | `/maintenance-rules/{id}` | save request with current `revision` → saved DTO |
| POST | `/maintenance-rules/{id}/pause` | `{revision}` → saved DTO |
| POST | `/maintenance-rules/{id}/resume` | `{revision}` → saved DTO |
| POST | `/maintenance-rules/run-due` | `{vehicleId?: guid}` → `FleetMaintenanceRunDto` |

Collection filters include `vehicleId`, `activeWorkOrderId`, `search`, and `status=enabled|paused|due`, applied before pagination. `activeWorkOrderId` locates the rule needed by the work-order completion form, including paused rules when no status filter is supplied. `status=due` selects enabled rules with a reached threshold, including those already awaiting a work order. `dueReasons` independently reports `date`, `odometer`, and/or `engine-hours`, even on a paused rule.

Operation lookups can specify the existing `permission` query parameter, for example `permission=Permissions.Fleet.Maintain` when completing an order. This still requires global `Permissions.Fleet.View`, then verifies the selected operation permission and applies its vehicle scope before filtering and pagination. Omitting `permission` retains the normal View scope.

The complete typed contract is in `Modules.Fleet.Contracts/FleetAutomationContracts.cs`. Distances are stored in kilometres and hours as decimal engine hours, with at most three decimal places. At least one positive interval is required. Calendar intervals support 1–36,500 days; the workspace time zone determines the calendar day.

On creation, an omitted initial threshold uses today's local date or the vehicle's current reading plus its configured interval. An explicitly supplied threshold can already be due. On update, omitting a threshold preserves it if the matching interval has not changed; changing the interval without supplying a threshold calculates a new threshold from the current date/reading. A threshold cannot be supplied without its corresponding interval. A rule's vehicle cannot change. The revision guard prevents lost edits.

## Triggering and completion

Any reached threshold makes an enabled rule eligible. A scan creates one open linked work order, using the rule's name, priority, and `blocksOperation` setting. `blocksOperation` defaults to `false`; reaching a preventive threshold alone does not change the vehicle's technical condition. A retired vehicle is skipped. Read endpoints never create orders.

An open or in-progress linked order prevents another order for that rule. Pausing the rule stops new orders and leaves its existing order intact. Cancelling an order does not count as service: the next scan closes that occurrence as cancelled and creates one replacement if the rule remains enabled and due. Pause a rule if no replacement should be generated.

Complete the generated order through the normal `/work-orders/{id}/complete` endpoint. The existing request now accepts an optional final `engineHours` field. That field is required when the linked rule has an hours interval; it cannot decrease the vehicle's last recorded engine hours. Odometer and safety checks remain the normal work-order requirements.

Successful completion atomically records the actual completion time and readings, closes the occurrence, clears the active order link, and recalculates every configured threshold:

- Next date = local completion date + interval days.
- Next odometer = actual completion odometer + interval kilometres.
- Next hours = actual completion hours + interval hours.

The current rule intervals determine the next cycle, including changes made while the order was open. Completion preserves a rule's paused state. Validation failure rolls back the order, readings, safety transition, and recurrence together.

## Background operation and concurrency

The host registers Hangfire job `fleet-maintenance-rules`, invoking `FleetMaintenanceAutomationJob.RunAsync` with UTC cron `*/5 * * * *`. It scans active, unexpired tenants, establishes each tenant context before resolving its database, and supports tenant-specific connection strings through the existing context factory. A tenant failure is collected while other tenants continue; the job then fails visibly so Hangfire retries. Retries use delays of 30, 120, and 600 seconds.

Automatic scans require a running API host and the configured Hangfire worker. The schedule does not promise execution while the installation is stopped. After it resumes, the next scan evaluates the current thresholds. The authenticated manual action is available for immediate operation.

Both automatic and manual scans share the existing Fleet/Organizations tenant advisory lock (`hashtextextended(tenantId, 4104)`) and a database transaction. Database constraints add one open occurrence per tenant/rule, a unique tenant/rule sequence, and a unique tenant/work-order link. Every foreign key carries the tenant ID. The internal host runner validates an explicit expected tenant; `FleetAccess` remains unchanged and is mandatory for the HTTP path.

`MaintenanceOccurrences` retains completed and cancelled links for audit. Fleet activity records rule creation, editing, pausing, resuming, triggering, and advancing, with the user-entered rule name as the summary. Scheduled changes use actor `fleet-automation`; interactive changes retain the caller's ID.

## Verification

`src/Tests/Fleet.Tests/FleetAutomationTests.cs` exercises the contract against the explicit PostgreSQL migration: separate due thresholds, local-calendar defaults, concurrent manual/background execution, retry uniqueness, database uniqueness, completion rollback and advancement, pause/cancellation behavior, vehicle state, tenant and organization scope, and actual job execution without an authenticated user. A host registration check verifies the scheduled method and cron.

On 2026-12-05, the Release module and test builds completed with zero warnings and errors. The full Fleet suite ran against a fresh PostgreSQL database using explicit migration `20261205115150_CompetitiveFleetOperations`: **75 passed, 0 failed, 0 skipped**, including **15 automation cases**, 13 finance cases, one operation-picker case, and 46 existing cases. The local TRX evidence is `.artifacts/competitive-tests/_43a372b57a0d_2026-12-05_15_54_30_net11.0.trx`.

The installed-system acceptance additionally checks the actual five-minute Hangfire execution over HTTP, with no manual trigger for its dedicated scheduled rule, and checks recurrence progress after backup/restore. That Docker/S3/SMTP/recovery gate remains separate from the PostgreSQL test result above.
