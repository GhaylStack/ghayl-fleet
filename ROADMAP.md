# Ghayl Fleet roadmap / اتجاه تطوير غيل Fleet

Fleet is for individual owners, shared vehicles, small teams, operating businesses and larger organizations. Work should start with the user's actual need: care for a vehicle, coordinate a task, or oversee a team.

**هذه خارطة مقترحات مرتبة، وليست مواعيد أو وعود إتاحة.** غيل Fleet يخدم الأفراد والفرق والمؤسسات، مع إجراءات يمكن تهيئتها دون فرض منهجية TMS على الجميع.

The sections below separate the implemented private core from proposed work. Release evidence and operational gates remain in [Delivery status](docs/DELIVERY-STATUS.md); availability boundaries remain in [Feature status](docs/marketing/feature-status.md). The suggested order can change after observing real operator needs.

## Implemented core / الأساس المنفذ

- Personal, team and organization settings with explicit approval and driver-assignment rules.
- Vehicle/driver records, organizational scopes and temporary assignments.
- Task creation, approval when required, scheduling, start/completion and conflict checks.
- Inspections, linked work orders, safety restrictions and service due thresholds.
- Liquid-fuel records, parts and stock movements, recorded costs and completed-trip distance.
- Vehicle CSV review/validation/import/export and authenticated vehicle QR shortcuts.
- Arabic/English, RTL/LTR, light/dark and responsive web interfaces.

“Implemented” refers to the private codebase and its recorded evidence. It does not mean that production hosting, optional integrations or every target environment has been accepted. Electric vehicles can use core records/tasks/maintenance; charging sessions are not implemented.

## Near-term proposals / مقترحات قريبة حسب الأولوية

### 1. Guided first-workspace onboarding

**Current flow:** a platform Root Admin provisions the tenant through Admin; that tenant's administrator then signs into Dashboard for the tenant and configures Fleet. There is no first-workspace wizard yet.

**Proposal:** guide that existing flow with clear provisioning status and a tenant-admin checklist. Offer a short starting path for vehicle care or team operations, then collect mode, currency, time zone, approval preferences and a first vehicle. Keep optional organizational setup available when needed.

**Acceptance outcome:** a new operator can reach a useful first task or service plan from a fresh tenant without guessing which application/account to use. Failed provisioning is recoverable; revisiting setup preserves progress. Root privileges stay in Admin, and the Dashboard checks the tenant administrator's actual permissions. Empty workspaces remain empty until records are deliberately added.

### 2. Reusable CSV mappings

**Proposal:** save named, tenant-scoped mappings from a user's source columns to Fleet vehicle fields, including explicit unit/date interpretation. Reuse the mapping for subsequent files while keeping the existing preview and validation step.

**Acceptance outcome:** a second file with the same shape can be reviewed without rebuilding the mapping. Changed headers, invalid units, duplicates and missing required fields produce actionable row/column errors before import. Mappings respect permissions; imports retain all-or-nothing validation and export formula protection. Bulk updates or rollback require a separate design.

### 3. Electric-vehicle charging as its own data model

**Proposal:** introduce charging sessions with vehicle, time, energy in kWh, actual cost/currency and optional location/source information. Start with deliberate manual entry; charger/provider ingestion belongs to a later integration.

**Acceptance outcome:** a charging session never passes through the liquid-fuel litres field. Validation, duplicate handling and reports preserve kWh and litres separately, with traceable costs and no unsupported range/battery-health estimates. Existing fuel records keep their original meaning, and mixed-fleet reports explain which inputs are included.

### 4. Offline inspection drafts

**Proposal:** allow an authorized user to prepare inspection drafts during weak connectivity, with visible draft/queued/synced/failed states and deliberate synchronization.

**Acceptance outcome:** a draft survives an application restart, retries do not duplicate inspections/work orders, and conflicting record revisions present an explicit resolution. The server rechecks permissions and safety rules when syncing. A local draft cannot clear a vehicle restriction; logout, revoked access and shared-device data retention have defined behavior. Validate real devices and network interruptions before advertising offline support.

### 5. Recurring service templates

**Proposal:** build reusable service templates on the existing date, odometer and engine-hour thresholds. Let operators choose how the next interval is calculated and whether a due event proposes or creates a draft work order.

**Acceptance outcome:** repeated processing creates one intended occurrence, missed intervals remain understandable, and pause/edit/completion behavior is explicit. Time-zone and calendar boundaries preserve the chosen schedule. Completing a service does not silently remove unrelated safety blocks or book a vehicle; operators can see why the next service is due.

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
