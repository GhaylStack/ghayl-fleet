# Driver speed evidence

## v1.1.0 · ملخص عينات السرعة

أدخل حد السرعة بالكيلومتر في الساعة عند تحديث بيانات المركبة. يتطلب الملخص نسبة العينات إلى سائق بتفويض مستقل واكتمال الفترة. لا تكفي الرحلة المجدولة لإثبات هوية السائق. لا تُستخدم العينات للحكم على سلامة القيادة.

With [device access](DEVICE-MAPPINGS.md), use `POST /api/v1/fleet/devices/{vehicleId}/refresh?bindingId=<id>&threshold=80`. The integer threshold accepts 0–255 km/h. The server selects the driver from the current policy. It needs a successful [diagnostic import](DIAGNOSTIC-IMPORT.md), an independently confirmed complete interval, matching driver revision and valid attribution. Position history alone cannot supply this summary.

Check `speed` separately from ingestion. A skipped evaluation can return null. Only a verified summary supplies `driverId`. Display the source label (`synthetic` or `device`), interval, threshold and sample counts together. Verify attribution, consent, retention and real device behavior independently before field use.

The internal Fleet reader reports observed live speed samples against an explicit threshold. Equal readings do not exceed it. Zero is a valid reported speed. Missing, unsupported and invalid readings stay distinct. The result cannot establish time above threshold, a traffic violation, driver fault or a score. Historical freeze frames never contribute.

## Trusted inputs

* For labeled reporting use `Diagnostics(...).ImportEvidenceAsync` in trusted ingestion. It applies the [operator diagnostic policy](DIAGNOSTIC-IMPORT.md) to the existing storage path and returns the private committed reference and normalized snapshot. Together they identify the exact tenant, installation, vehicle, mapping ID and revision, device and event instant. An identical replay returns the same row ID and source digest. Keep the entire return value out of logs, browser requests and ordinary activity feeds. A missing receipt cannot establish coverage.
* Independently establish driver identity and reporting rights for the whole requested interval. Bind the verified attribution ID and revision, driver revision and exact ingestion receipts to that decision. A trip assignment, an approved device mapping or the presence of local rows alone cannot establish who drove or whether the history is complete.
* Supply a trusted local `IFleetDriverCoveragePolicy` only when the source confirms completeness, including late arrivals, corrections, changes of driver, revocation and retention. Serialize policy changes with the tenant lock or provide equivalent consistency. Never construct coverage by enumerating stored rows or accepting a client assertion. Return no proof whenever provenance is uncertain.
* `StoredDriverSpeedAsync` rechecks current Manage and vehicle owner access, active mapping and diagnostics policy, active same-unit driver, and the entire coverage decision before returning data. Shared vehicles require unrestricted organization scope. The closed-open UTC interval is at most one day with microsecond precision. More than 1,000 captures, more than 4 MiB of stored JSON, mismatched or expired evidence and missing approvals make this path unavailable. A confirmed complete interval with no valid live speed returns insufficient-data and null metrics.

## Operator summary

Construct the scoped adapter only with server-selected policies. The coverage authority independently classifies its evidence as `synthetic` or `device`. Require agreement with the active source profile and each restored receipt. Unclassified history stays outside this view.

```csharp
var diagnostics = service.Diagnostics(installation, registry, sources);
var report = await diagnostics.DriverSpeedAsync(driverId, vehicleId, fromInclusive,
    untilExclusive, thresholdKmh, coverage, ct);
```

This local read returns only the source label, UTC bounds, explicit km/h threshold, sample counts and nullable peak and above-threshold count. Show the label with every summary. An observed zero means zero speed at that sample. It cannot establish that the vehicle stayed still throughout the interval. A verified empty interval or one without usable live readings returns `insufficient-data` and null metrics. Missing permission or uncertain coverage returns `unavailable` without a summary. Never turn either state into a driver score.

The Fleet test filter `FullyQualifiedName~FleetDriverOperator` includes an isolated PostgreSQL case. Supply the disposable test connection and check that the database case ran. The synthetic attribution manifest is independent of the stored rows. No hardware or external provider participates.

## Historical pre-registration state · superseded by v1.1.0

No production attribution registry, completeness source, host registration or route is provided. The optional standalone reader also requires a trusted history implementation that binds each capture to the approved interval and grant. Keep both paths disabled until independent driver confirmation, consent, retention and deletion, correction history, real approved source behavior, migrated PostgreSQL isolation tests, access review and privacy-safe presentation have been verified. Do not assume that retaining a vehicle observation grants permission to report on a driver.
