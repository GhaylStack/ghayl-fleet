# Device mapping decisions

This internal draft has no route, provider call, registration, activation switch or migration. Keep it isolated until an explicit migration, model snapshot and PostgreSQL tests are reviewed. In particular the ownership change and retirement path now needs the mapping table.

## Authority and scope

Only trusted server code may select ApprovedFleetInstallation from an approved tenant registry. Resolve approval and retention IDs against authoritative policy records before calling this service. Those registry and evidence checks remain integration work. Never bind these types to HTTP input. The decision stores numeric provider device ID, opaque nonempty GUID references and server audit metadata. It stores no connection details, credentials, free-text reasons or coordinates. Generic entity diffs and the broader activity feed are deliberately avoided. Restricted history retains creation and closure actors, timestamps, reason, revision and predecessor.

Fresh Manage and active current owner scope are required. Temporary beneficiary access is insufficient. Shared vehicles require fresh unrestricted organization access. An explicit position approval and an explicit diagnostics approval are independent. At least one is required. Omission denies that capability. Neither reference constitutes verification by itself.

## Lifecycle

* Add a bounded half-open interval. Omit its start for immediate effect. Otherwise schedule a future instant. Past starts, sub-microsecond timestamps and spans over the existing 366-day Fleet period limit are rejected. Adjacent intervals are allowed. A device and a vehicle each have at most one overlapping assignment per tenant and installation.
* Replace by supplying the old ID and revision. This closes the prior decision immediately and inserts a new linked decision atomically. A future replacement therefore creates a gap. To schedule an adjacent handover without that gap, add the next non-overlapping window. Explicit revocation also requires a revision. Neither action erases history.
* A unit transfer, ownership category change or transition into retirement closes outstanding mappings across installations inside the vehicle transaction. Returning to an earlier owner or operational status never reopens them. Listing is paged and limited to the current owner and chosen installation. A separate restricted retention process must handle historical records after transfer.
* ResolveDeviceMappingAsync requires a currently live mapping covering both inclusive range endpoints. A single instant is valid. Call before external work, release the lock, then resolve again inside FleetWriter immediately before persistence. Compare the whole snapshot, including actor, capability, evidence, mapping ID and revision. Replacement starts a new revision sequence. The earlier position-reader grant shape needs this identity before activation. A lookup is not permission to expose telemetry to normal Fleet readers.

Before integration, review migration-level overlap protection, concurrent races and rollback, configuration and consent revocation, active account changes, retention enforcement and deletion, metadata-only diagnostics and scoped read permissions. Validate real approved devices and provider behavior independently.
