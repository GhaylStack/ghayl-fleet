# Supported scope and limitations

Ghayl Fleet is in private acceptance. Consult [delivery evidence](docs/DELIVERY-STATUS.md) before choosing a deployment date.

## Product scope

- The primary product is the responsive web workspace and authenticated API. Arabic and English are the product languages; inherited platform catalogs may remain available internally.
- The preview operates with entered records. Optional GPS, read-only diagnostics, route estimates and AI assistance require their own provider, data, hardware or authorization checks. Fuel-card reconciliation has an internal import draft in the R3 source and requires review before release.
- Ghayl AI is an optional, separate integration opportunity. Unconfigured AI does not generate recommendations or block operations.
- The Expo mobile foundation is inherited and experimental. Web acceptance does not establish Android/iOS readiness, store signing, push delivery or offline synchronization.
- One-shot service reminders and recurring maintenance rules are separate records. Recurring rules create work orders when recorded date/km/hour bounds are reached; their registered schedule is every five minutes when job infrastructure is running and applies to active, unexpired tenants. This is not sensor ingestion or autonomous workshop execution. Paused rules stop new generation; active orders still require an operator's completion and safety checks.
- Electric vehicles are supported as vehicle, journey and maintenance records. Liquid-fuel entry is rejected for electric vehicles; charging sessions, kWh consumption and charging-provider integrations are not implemented.
- Reports summarize entered costs in the workspace currency: liquid fuel, completed work-order actual totals and seven additional expense categories. Stock movements and open estimates are not added again. Cost per kilometre uses visible completed-trip readings and is null without recorded distance; it does not represent all physical mileage. There is no depreciation, exchange-rate conversion, tax accounting, complete TCO valuation or unsupported savings estimate.
- Expense dates use the workspace's calendar day and cannot be future dates. Monetary inputs support three decimal places. Currency changes are locked after financial records exist. Correcting an expense requires the current revision and owner-level Manage scope.
- Vehicle/part warranty records calculate scheduled, active, expiring and expired states from entered dates and recorded odometers. They do not automatically approve claims, infer terms or establish coverage. Part warranty odometer checks require an associated vehicle; no serialized-part lifecycle or provider warranty integration is implied.
- Workspace-level records and records assigned to an organizational unit have distinct visibility rules. Grant workspace-wide access only where needed.

## Interface scope

- Guided setup and reusable CSV column mappings are implemented with the finance and recurrence interfaces. The earlier installed browser run exercised these journeys. The combined candidate requires its own acceptance. [Delivery evidence](docs/DELIVERY-STATUS.md)
- The mapping design stores column names/field assignments in browser-local storage keyed to the signed-in tenant and user. It does not store CSV rows, synchronize across devices or provide a server-side mapping registry. Local checkpoints for guided setup have the same browser/account boundary; operational settings are saved through the authenticated settings API.
- CSV input uses UTF-8, a 1 MB/500-row limit, canonical km/engine-hour values and ISO calendar dates. Arbitrary unit/date inference, Excel workbook import, bulk vehicle updates and import rollback are not part of this addition. Server validation and all-or-nothing import remain required.

تعمل المعاينة على السجلات المدخلة. يتطلب التتبّع والتشخيص للقراءة فقط وتقدير المسارات والمساعدة بالذكاء الاصطناعي تحققات مستقلة بحسب المزوّد والبيانات والأجهزة والصلاحيات. يتضمن مصدر R3 مسودة داخلية لاستيراد أدلة بطاقات الوقود وتخضع التسوية للمراجعة قبل الإتاحة. تبقى خرائط CSV وتقدم التهيئة في المتصفح وفق نطاق الحساب ومساحة العمل. [حالة المزايا](docs/marketing/feature-status.md) · [أدلة التسليم](docs/DELIVERY-STATUS.md)

## Deployment scope

- Use the pinned SDK, dependencies and PostgreSQL image. Upgrades require migration and regression checks.
- The source-download setup scripts prepare independent local credentials and HTTP localhost origins while preserving an existing configuration/data. They require Docker with Linux containers. A PowerShell installer-contract check with a fake Docker CLI is distinct from a full Windows Docker installation.
- The historical Linux ZIP runs covered an isolated default-database recovery and a later two-local-database recovery. The combined candidate and its target environment require independent container, email, storage, TLS, backup and recovery acceptance. [Delivery evidence](docs/DELIVERY-STATUS.md)
- Inherited PDF features require the matching Playwright Chromium and a host supporting its sandbox. Do not disable the sandbox to make a production deployment pass.
- Back up the tenant catalog, every tenant database, uploaded files and required data-protection material together. One database is insufficient for tenants using separate databases.

Remaining acceptance work stays visible in the delivery record. Repository visibility, Pages, packages and official release publication remain on hold until the owner authorizes publication.
