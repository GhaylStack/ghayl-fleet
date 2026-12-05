# Supported scope and limitations

Ghayl Fleet is in private acceptance. Consult [delivery evidence](docs/DELIVERY-STATUS.md) before choosing a deployment date.

## Product scope

- The primary product is the responsive web workspace and authenticated API. Arabic and English are the product languages; inherited platform catalogs may remain available internally.
- GPS tracking, OBD/CAN telemetry, fuel-card feeds, route optimization and diagnostic AI require external services or hardware. Installing Fleet does not connect them.
- Ghayl AI is an optional, separate integration opportunity. Unconfigured AI does not generate recommendations or block operations.
- The Expo mobile foundation is inherited and experimental. Web acceptance does not establish Android/iOS readiness, store signing, push delivery or offline synchronization.
- Date, distance and engine-hour service thresholds are operational records. They do not imply sensor ingestion or autonomous maintenance execution.
- Electric vehicles are supported as vehicle, journey and maintenance records. Liquid-fuel entry is rejected for electric vehicles; charging sessions, kWh consumption and charging-provider integrations are not implemented.
- Reports summarize recorded costs in the workspace currency. They do not perform exchange-rate conversion, tax accounting or unsupported savings estimates.
- Workspace-level records and records assigned to an organizational unit have distinct visibility rules. Grant workspace-wide access only where needed.

## Deployment scope

- Use the pinned SDK, dependencies and PostgreSQL image. Upgrades require migration and regression checks.
- Containers, email, storage, TLS, backups and restore drills need validation in the target environment. Local build success does not prove their configuration.
- Inherited PDF features require the matching Playwright Chromium and a host supporting its sandbox. Do not disable the sandbox to make a production deployment pass.
- Back up the tenant catalog, every tenant database, uploaded files and required data-protection material together. One database is insufficient for tenants using separate databases.

Remaining acceptance work stays visible in the delivery record. Repository visibility, Pages, packages and official release publication remain on hold until the owner authorizes publication.
