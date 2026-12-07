# Ghayl Fleet roadmap / اتجاه تطوير غيل Fleet

Fleet is for individual owners, shared vehicles, small teams, operating businesses and larger organizations. Work should start with the user's actual need: care for a vehicle, coordinate a task, or oversee a team.

**توضح هذه الخارطة ما نُفّذ، وما يجري قبوله، وما يُقترح لاحقًا؛ وليست مواعيد أو وعود إتاحة.** غيل Fleet يخدم الأفراد والفرق والمؤسسات، مع إجراءات يمكن تهيئتها دون فرض منهجية TMS على الجميع.

The sections below separate the implemented private core, current interface acceptance and proposed work. Release evidence and operational gates remain in [Delivery status](docs/DELIVERY-STATUS.md); availability boundaries remain in [Feature status](docs/marketing/feature-status.md). The suggested order for future work can change after observing real operator needs.

## Implemented core / الأساس المنفذ

- Personal, team and organization settings with explicit approval and driver-assignment rules.
- Vehicle/driver records, organizational scopes and temporary assignments.
- Task creation, approval when required, scheduling, start/completion and conflict checks.
- Inspections, linked work orders, safety restrictions and service due thresholds.
- Recurring maintenance rules by day, recorded kilometre or engine hour, with generated work orders, pause/resume and completion-based next cycles.
- Liquid-fuel records, parts and stock movements, plus a seven-category expense ledger with currency/date validation and revision-checked corrections.
- Vehicle/part warranties with provider/reference, date or kilometre bounds, four computed states and actionable expiry warnings.
- Recorded-cost summaries combining fuel, completed work-order actual totals and additional expenses exactly once, with completed-trip distance and a null cost/km when no distance is recorded.
- Vehicle CSV review/validation/import/export and authenticated vehicle QR shortcuts.
- Arabic/English, RTL/LTR, light/dark and responsive web interfaces.

The expanded server has passed **75 tests against explicit migrations in real disposable PostgreSQL**, including 13 finance tests and the 16-entity model/snapshot check. See [current backend evidence](docs/acceptance/competitive-backend.json). Recurring generation has a registered five-minute job when the job infrastructure is running, plus an authorized manual run; active work-order occurrences are protected against duplication. Warranty state is a recorded-bound calculation, not a provider's coverage decision. Recorded costs do not include depreciation, currency conversion or complete ownership accounting.

“Implemented” refers to the private codebase and its recorded evidence. The expanded interface and full source-download/restore acceptance remain separate gates. It does not mean that production hosting, optional integrations or every target environment has been accepted. Electric vehicles can use core records/tasks/maintenance; charging sessions are not implemented.

## Current interface work under acceptance / واجهات يجري استكمال قبولها

### Guided Fleet setup

**Existing provisioning flow:** a platform Root Admin provisions the tenant through Admin; that tenant's administrator then signs into Dashboard for the tenant and configures Fleet.

**Current implementation:** a short Dashboard path saves operating profile, currency, time zone, units and operational controls through Fleet's settings API. Its progress/checkpoint is saved locally in the current browser for the signed-in user and tenant. It neither provisions a tenant nor grants permissions, and progress is not synchronized across devices.

**Acceptance gate:** verify the real tenant-admin journey, persisted server settings, permission-aware controls, revisiting setup and Arabic/English layouts. Root privileges remain in Admin. Empty workspaces remain empty until records are deliberately added. These interface checks are being completed; the server test total alone does not establish them.

### Reusable CSV column mappings

**Current implementation:** map custom source columns to vehicle fields, preview the mapped rows, request server validation and confirm import. UTF-8 CSV is limited to 1 MB and 500 rows. Dates use `YYYY-MM-DD`, and readings use canonical kilometres/engine hours. An optional owning unit applies to the whole batch; leaving it empty creates workspace-shared records under the existing permissions.

Reusable mappings store only source column names and their field mappings, locally in this browser and keyed by tenant and user. CSV rows are not saved with them. The standard template still maps automatically. This is not a server mapping registry or cross-device synchronization.

**Acceptance gate:** verify mapping reuse, changed headers, required fields, invalid rows, tenant/user separation and server confirmation through the actual interface. Imports retain atomic server validation and export formula protection. XLSX, arbitrary unit/date inference, bulk updates and rollback require separate designs.

### Finance and recurring-maintenance interface

Expenses, warranties, recorded-cost summaries and recurring-rule controls are being wired into resource pages, vehicle context and reports. Their server contracts and PostgreSQL results are available; their current browser fixtures and installed end-to-end acceptance are recorded separately in [Delivery status](docs/DELIVERY-STATUS.md).

See the staged [Phase 2 competitive roadmap / خارطة المرحلة الثانية](docs/PHASE-2.md) for the owner-approved development sequence and acceptance gates. The proposals below remain design context, not completed features.

## Future proposals / مقترحات التطوير التالية

### 1. Electric-vehicle charging as its own data model

**Proposal:** introduce charging sessions with vehicle, time, energy in kWh, actual cost/currency and optional location/source information. Start with deliberate manual entry; charger/provider ingestion belongs to a later integration.

**Acceptance outcome:** a charging session never passes through the liquid-fuel litres field. Validation, duplicate handling and reports preserve kWh and litres separately, with traceable costs and no unsupported range/battery-health estimates. Existing fuel records keep their original meaning, and mixed-fleet reports explain which inputs are included.

### 2. Offline inspection drafts

**Proposal:** allow an authorized user to prepare inspection drafts during weak connectivity, with visible draft/queued/synced/failed states and deliberate synchronization.

**Acceptance outcome:** a draft survives an application restart, retries do not duplicate inspections/work orders, and conflicting record revisions present an explicit resolution. The server rechecks permissions and safety rules when syncing. A local draft cannot clear a vehicle restriction; logout, revoked access and shared-device data retention have defined behavior. Validate real devices and network interruptions before advertising offline support.

### 3. Shared service-template libraries

**Current foundation:** vehicle-specific recurring rules already create work orders and advance day/km/hour thresholds from actual completion. Pausing stops future generation; cancelling an active order leaves an enabled, still-due rule eligible for a replacement.

**Proposal:** add reusable libraries for applying a reviewed service definition to multiple vehicles, with an explicit choice to copy or follow later template revisions. Alternative calendar or missed-cycle policies would require deliberate design rather than changing the existing completion-based rule silently.

**Acceptance outcome:** operators can see which template revision a rule uses and review any proposed update. Applying or changing a template preserves permissions, active occurrences and safety restrictions; it does not create duplicate work orders or rewrite completed history.

## Provider- or data-dependent proposals / مقترحات تحتاج بيانات أو مزودين

### Optional, sourced Ghayl AI assistance

**Proposal:** begin with read-only searches of approved guidance and summaries of permitted vehicle history. Keep the integration optional and inactive until its provider, data handling and permissions are configured.

**Acceptance outcome:** factual answers link to the records/documents used and remain inside the requesting user's tenant and organizational scope. Missing or conflicting evidence is stated plainly; unavailable providers leave normal operations usable. Evaluate realistic Arabic/English questions, permission changes and untrusted document content before enabling access. No autonomous approvals, safety clearance, unsupported failure predictions or synthetic answers presented as live output.

### Provider-neutral telematics adapters

**Proposal:** define a small adapter boundary for selected location, odometer or diagnostic events. Preserve provider/source identity, measurement units, event time and freshness without making the core application depend on a particular tracker vendor.

**Acceptance outcome:** a deliberately selected provider/device path works with its real authorization and compatibility limits. Duplicate, delayed and out-of-order events are handled, disconnected data is clearly stale, and conflicts with manual readings are reviewable. Telemetry does not silently bypass booking or safety rules. Hardware, subscriptions, installation and data terms are assessed separately; maps and routing are not implied.

## How proposals become product work / اعتماد المقترحات

1. Start with a concrete operator problem and a small reviewable workflow for an individual or a team.
2. Agree on the data model, permissions, failure behavior and useful acceptance outcome before promising a feature.
3. Validate the outcome through the real server and relevant devices; keep fixture demonstrations labelled.
4. Check Arabic/English, keyboard access, small screens, units and clear recovery from errors.
5. Update feature status and delivery evidence only after the outcome is demonstrated; keep external dependencies and unfinished work visible.

The direction is informed by the documented practices in [Competitor practices](docs/marketing/competitor-practices.md): contextual vehicle actions, review before import, inspection follow-up, service thresholds and understandable cost inputs. That research supports design decisions; it is not a ranking, a claim of feature parity or evidence that the proposals above are already available.
