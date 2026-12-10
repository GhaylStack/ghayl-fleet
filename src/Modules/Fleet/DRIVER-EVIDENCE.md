# Driver speed evidence

The internal Fleet reader reports observed live speed samples against an explicit threshold. Equal readings do not exceed it. Zero is a valid reported speed. Missing, unsupported and invalid readings stay distinct. The result cannot establish time above threshold, a traffic violation, driver fault or a score. Historical freeze frames never contribute.

## Trusted inputs

* Use the committed private reference from `ImportDiagnosticEvidenceAsync` together with its normalized snapshot to identify the exact tenant, installation, vehicle, mapping ID and revision, device and event instant. An identical replay returns the same row ID and source digest. Keep this evidence out of logs, browser requests and ordinary activity feeds.
* Independently establish driver identity and reporting rights for the whole requested interval. Bind the verified attribution ID and revision, driver revision and exact ingestion receipts to that decision. A trip assignment, an approved device mapping or the presence of local rows alone cannot establish who drove or whether the history is complete.
* Supply a trusted local `IFleetDriverCoveragePolicy` only when the source confirms completeness, including late arrivals, corrections, changes of driver, revocation and retention. Serialize policy changes with the tenant lock or provide equivalent consistency. Never construct coverage by enumerating stored rows or accepting a client assertion. Return no proof whenever provenance is uncertain.
* `StoredDriverSpeedAsync` rechecks current Manage and vehicle owner access, active mapping and diagnostics policy, active same-unit driver, and the entire coverage decision before returning data. Shared vehicles require unrestricted organization scope. The closed-open UTC interval is at most one day with microsecond precision. More than 1,000 captures, more than 4 MiB of stored JSON, mismatched or expired evidence and missing approvals make this path unavailable. A confirmed complete interval with no valid live speed returns insufficient-data and null metrics.

## Activation remains pending

No production attribution registry, completeness source, host registration or route is provided. The optional standalone reader also requires a trusted history implementation that binds each capture to the approved interval and grant. Keep both paths disabled until independent driver confirmation, consent, retention and deletion, correction history, real approved source behavior, migrated PostgreSQL isolation tests, access review and privacy-safe presentation have been verified. Do not assume that retaining a vehicle observation grants permission to report on a driver.
