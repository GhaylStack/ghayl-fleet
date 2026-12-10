# Operator diagnostic import

This internal service reads one previously captured observation for a vehicle. It has no registered HTTP route, upload, command, connection setting or automatic import. A trusted server must first resolve the installation, an independent local approval registry and an approved read-only source policy. Never construct those from request fields. See [device mapping decisions](DEVICE-MAPPINGS.md).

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

Before enabling an operator surface, supply independently verified policy and retention implementations, a qualified read-only adapter, permission and privacy tests at the installed boundary, visible source labels and approved device evidence for supported vehicles. The synthetic fixture must remain in tests.
