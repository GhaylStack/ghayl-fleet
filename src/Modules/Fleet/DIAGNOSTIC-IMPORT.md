# Operator diagnostic import

## v1.1.0 · استيراد قراءات التشخيص

عند تحديث بيانات المركبة، يستورد الخادم دفعة قراءات معتمدة محليًا ويعرض مصدر أحدث قراءة ووقتها ووحداتها. يقتصر المسار على القراءة. يبقى توافق المحوّل والمركبة الفعليين بحاجة إلى اختبار ميداني.

With [device access and diagnostic consent](DEVICE-MAPPINGS.md), `POST /api/v1/fleet/devices/{vehicleId}/refresh?bindingId=<id>` reads `<vehicle-guid>.captures.json` on the server. Supply a [DeviceBatch](Modules.Fleet/Services/FleetDeviceFeed.cs) with `mappingId`, `mappingRevision`, `from`, `until`, `complete` and 1–50 `captures` with unique capture IDs. Use a half-open UTC interval inside the approved window, at most one day and with microsecond precision. Only assert completeness for independently confirmed coverage. The caller cannot upload files or send vehicle commands.

Read `ingestion` for import state (`disabled`, `unavailable`, `invalid-capture` or `ok`) and `latest` for the separately authorized stored observation. The feed validates the batch before importing each observation. An interrupted import can leave earlier receipts committed. Retry with identical IDs and content. Only a complete, independently attributed batch can contribute to [driver sample summaries](DRIVER-EVIDENCE.md).

## Internal single-observation adapter

A trusted server resolves the installation, local approval registry and approved read-only source policy. Never construct these from request fields.

```csharp
var diagnostics = service.Diagnostics(installation, registry, sources);
var imported = await diagnostics.ImportAsync(vehicleId, fromUtc, toUtc, ct);
var latest = await diagnostics.LatestAsync(vehicleId, fromUtc, toUtc, ct);
```

Use import only on an explicit operator action. Latest reads local storage. Both take a closed UTC window of at most one day at microsecond precision, ending no later than now. Fresh Manage and current owner authority, one active diagnostics mapping and independently verified approval for the whole window are required. An existing transaction prevents the operation. Approval is checked under the tenant lock before reading, again before storing and again before disclosure. A grant lost after commit can hide a stored result. A matching retry keeps the first observation time.

The local registry must resolve the exact current actor and mapping against consent, installation rights and retention policy. Return no approval on ambiguity or withdrawal. Advance its positive policy revision for any change, including provider replacement or reinstatement. The local source policy must supply a stable adapter instance, exact mapping, supported capabilities, approved retention and an explicit origin of `device` or `synthetic`. Keep the adapter asynchronous, observe cancellation and bound reads at the transport. The service limits the asynchronous wait to five seconds. Keep all internal references local and omit observations and credentials from logs.

A successful view includes the origin, event time, provider receipt, first observation, expiry, readings with supported units, reported trouble codes and supplied freeze frames. Always show the origin with the observation. Missing or unsupported readings stay explicit. The service offers no diagnosis. A conflicting retry returns conflict. Invalid captures and unavailable results contain no observations.

The stored profile digest binds the origin and policy revision. Existing unclassified history stays private. Changed approvals cannot silently relabel prior captures. Latest fails closed if the newest in-window row cannot be verified. There is no automatic sharing with driver analytics. Expiry starts at the earliest included event. Schedule the existing workspace-authorized purge in clean scopes and verify separate removal from provider storage, exports and backups under the approved policy.

## Synthetic verification

Run the Fleet test filter `FullyQualifiedName~FleetDiagnosticOperator` with the repository test connection pointed at an isolated disposable PostgreSQL instance. Confirm the database case actually ran. The explicit test-only fixture supplies a synthetic coolant observation, pending code and saved frame. It uses the same mapping, validation, normalization, transaction, replay and purge services as any approved source.

Before enabling a real source, supply independently verified policy and retention implementations, a qualified read-only adapter, permission and privacy tests at the installed boundary, visible source labels and approved device evidence for supported vehicles. The synthetic fixture must remain in tests.
