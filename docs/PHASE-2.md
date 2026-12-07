# Phase 2 · Competitive Fleet capabilities / المرحلة الثانية

Private staged development. A planned capability is not a shipped feature.
Keep the verified core and its release gates independent. No paid service, live-provider
claim or production data; all hardware/provider integrations are optional and tested
with real selected devices or services before any availability claim.

| Step | Scope | Acceptance gate |
| --- | --- | --- |
| 01 | Fuel card CSV reconciliation / مطابقة معاملات الوقود | Canonical import and mapping, server validation, tenant/unit authorization, unique provider/reference per tenant, explicit review and audited matching; no card credentials or duplicate cost. PostgreSQL, real HTTP and AR/EN browser checks. |
| 02 | EV charging / الشحن الكهربائي | Separate kWh sessions, actual cost and currency, eligible vehicle, time and duplicate validation, reports never mix litres and kWh; migration, authorization and browser checks. |
| 03 | Advanced analytics / التحليلات | Traceable cost and utilization metrics; explicitly distinguish actual recorded cost from assumptions/depreciation; independent reconciliation, export and permission checks. |
| 04 | Native mobile / تطبيقات الهاتف | Core driver and supervisor journeys, secure session and logout, device-level Android/iOS acceptance. Signing/store availability remain separate gates. |
| 05 | Offline / العمل دون اتصال | Start with inspection drafts; bounded local storage, retry idempotency, revision conflict UI, server permission recheck, logout/revocation and interrupted-network tests on devices. |
| 06 | GPS / التتبع | Provider-neutral ingest, real opt-in test tracker, freshness, duplicates and delayed events; scoped location access and retention. No manufactured telemetry. |
| 07 | OBD-II / التشخيص | Approved read-only compatible hardware adapter, unit/time provenance, real device test; no remote safety overrides. |
| 08 | Routing / المسارات | Optional self-hosted routing with correctly licensed map data, feasible routes and explicit limitations; compare actual scenarios and never claim live traffic without a source. |
| 09 | Driver analytics / تحليل القيادة | Explainable metrics from authorized real events; missing-data indicators, consent/retention and permission tests. No unsupported safety judgments. |
| 10 | Predictive maintenance and AI / الصيانة التنبؤية والذكاء | Optional interface to Ghayl AI, evidence-bound assistance, measured quality on representative data, explicit uncertainty; no automatic approvals or maintenance/safety clearance. Core works without it. |

## Step 01 breakdown / تفصيل الخطوة الأولى

- **01A (foundation):** dependency-free canonical CSV parser; no endpoint or UI yet.
- **01B:** server-owned canonical validation, schema and explicit migration; tenant/unit and unique transaction constraints, no raw file or card numbers stored.
- **01C:** review, scoped matching and audited confirmation; duplicate/ambiguous/unmatched records remain explicit, with no automatic fuel creation or cost duplication.
- **01D:** AR/EN import mapping and preview, keyboard/small-screen workflow, permission and export safety.
- **01E:** real PostgreSQL, HTTP, browser and installed-system regression evidence; update documentation and notify the owner only when all gates pass.

### Evidence and work in progress / الأدلة والعمل الجاري

- **01A:** focused CSV foundation CI succeeded on exact commit `1f0dbec2468c46603de06f9b3e20c095b7b152ce` ([run 47738569492](https://github.com/GhaylStack/ghayl-fleet/actions/runs/47738569492), 2026-12-07). This is parser-only evidence, not acceptance of Step 01.
- **01B (first slice):** internal server validator and localized, value-free errors; exact decimal parsing, server clock tolerance (5 minutes), workspace currency equality, batch-local duplicate detection, no raw file or credentials. Tests added; backend compilation and execution are pending. No entity, migration, API, logging or database change in this slice.
- **01B (preview alignment):** tightened the browser parser against the server validator's documented lexical boundary: validate ASCII provider before case normalization, reject leading/trailing whitespace instead of silently trimming, count 12 total decimal digits even when fragmented, and exclude supplementary-plane vehicle-code characters. 23 additional regression cases; 49/49 local Node 22.16.0 tests and standalone strict TypeScript 5.8.3 check passed on the changed files with the existing `parseCsv` function copied verbatim into an isolated harness (not the full Dashboard build). Git blob IDs for the tested parser and test file: `bef236216fc0731fc0feb6d3dee7fc7895e16788`, `173b54298bb55e9ec36cde233286ffcafd6ced2c`. Pinned Node 26 CI, .NET compilation, cross-runtime Unicode version equivalence, server clock and workspace currency checks remain unverified. No new dependency or automatic CI run. **العربية:** توحيد ضوابط المعاينة مع عقد الخادم لمنع تنظيف المدخلات المرفوضة بصمت، مع 49 اختباراً محلياً ناجحاً. لا يمثل ذلك قبولاً للميزة أو تحققاً من الخادم.
- **01B (storage draft):** added a separate, non-financial-evidence table with tenant-scoped unique provider/transaction reference (explicit PostgreSQL C collation), tenant + vehicle foreign key, bounded decimal amounts/litres/odometer, strict ASCII provider/reference checks and workspace currency-change lock. No raw CSV/card columns, no endpoint, no automatic fuel record or cost change. Explicit migration, target model and snapshot were authored by adapting the existing EF migration structure, not generated or executed by EF tooling. Four PostgreSQL test cases and the model-count assertion are included, not run; .NET 11 and PostgreSQL are unavailable in the current local environment. No new package or workflow. **العربية:** أضيفت مسودة تخزين مستقلة للمعاملات مع منع التكرار داخل المؤسسة وربط المركبة بالمؤسسة نفسها وقفل تغيير العملة. لم تُنفذ اختبارات قاعدة البيانات أو الترحيل بعد. يجب إثبات توافق النموذج والترحيل والترخيص والأمان قبل الاعتماد. The down migration drops imported evidence; rehearse only on disposable databases, and require backup/export before any rollback after real imports. Owner-unit authorization and transaction-level validation remain service requirements; the FK alone is not authorization. Stored identifiers are constrained but this is not general PAN detection.
- **01B (owner-scoped import service draft):** internal validate-only / confirm operation under the existing tenant advisory transaction lock. Requires Fleet Manage, resolves invariant-uppercase vehicle codes through owner scope only, verifies active units, revalidates current workspace currency and time, rejects retired/electric vehicles and checks existing tenant-wide references before any writes. Whole batch is rejected if any row fails; duplicate conflicts are generic (the existence of a conflicting reference can still be inferred by an authorized importer; evaluate before HTTP exposure). Successful confirmation creates only imported evidence and a value-free activity record, never a fuel entry, odometer change or cost. Seven new PostgreSQL service tests cover preview, scoped authorization, beneficiary denial, mixed-batch rejection, duplicate rejection across units, concurrent confirmation and post-preview changes. Auth and organization collaborators are fixture substitutes, not real HTTP acceptance. Source reviewed against existing patterns; no .NET build or PostgreSQL tests run. No package, migration, endpoint, new workflow or CI dispatch in this slice. Retired vehicles are deliberately rejected even for historical receipts until an authorized historical-import policy is agreed. Existing activity records are scoped by their captured unit; review ownership transfer and activity visibility before exposing fuel-card APIs. **العربية:** مسودة خدمة استيراد داخلية تحت قفل معاملات المؤسسة، بصلاحية الإدارة ونطاق المالك فقط، مع معاينة بلا حفظ ورفض كامل للدفعة عند التعارض وتسجيل تدقيق بلا قيم حساسة. سبعة اختبارات جديدة لم تُنفّذ بعد؛ لا يوجد مسار HTTP متاح للمستخدم. سياسة المركبات المتقاعدة وتدقيق الصلاحيات بعد نقل الملكية تحتاج مراجعة قبل الإتاحة.
- **01B (bounded JSON boundary draft):** internal UTF-8 JSON reader with a 1 MiB pre-parse byte cap, 1–500 rows, maximum nesting depth, exact eight-property allowlist and decoded field length checks. Rejects unknown/duplicate properties (including escaped equivalent names), JSON numbers, omitted fields, null except for odometer, malformed UTF-8/JSON and nested values; sanitizes parser errors without retaining source exceptions. An internal adapter checks Manage before decoding and passes an explicit preview/confirm mode to the existing transactional service. No HTTP route, transport stream cap, request logging changes or UI is enabled. Added 28 xUnit cases (including data-driven cases); compilation and execution remain pending. No dependency or workflow addition. **العربية:** مسودة حد استقبال JSON داخلي بسقف ميبيبايت واحد و500 صف، مع رفض الحقول الزائدة والمكررة وأنواع البيانات المخالفة ورسائل أخطاء عامة لا تعرض المدخلات. لا يوجد مسار HTTP؛ يلزم فرض الحد على التدفق قبل تجميع الطلب والتحقق من إعدادات السجلات والاختبارات الفعلية قبل الإتاحة.
- **01B remaining:** verify validator against the actual pinned SDK; enforce an agreed ISO currency membership policy (current workspace settings only check three letters), enforce the drafted JSON byte and field limits at the actual HTTP stream boundary (including decompression if enabled), and verify redacted diagnostics, review and verify the drafted owner-scope vehicle resolution and transactional import; compile and verify the drafted uniqueness, schema/migration and currency-change lock against actual PostgreSQL, including concurrent import, rollback and recovery. Strict server checks take precedence over preview: 12 total decimal digits in any identifier are conservatively rejected, no astral vehicle-code characters, no whitespace, and optional odometer must be JSON null. Preview lexical alignment has been implemented; verify mapping and both runtimes before exposing the endpoint.
- **01C–01E:** not started. Step 01 remains unaccepted. No main merge or public release.
- Billing/runner-minute balance is not available to the current connector. Do not start broad or repeat CI until the free-minute budget can be verified; preserve test changes in the draft in the meantime.

### Canonical format / الصيغة الأولية

provider,transactionId,vehicleCode,occurredAt,amount,currency,litres,odometerKm

All eight headers required, any order. No additional columns. A missing odometer is blank, never zero by default.
UTF-8 text, at most 1 MiB and 500 nonempty data rows. Decode file bytes strictly before calling the parser.
Use explicit ISO timestamps with Z or numeric UTC offset, three ASCII uppercase currency letters, decimal dot
and up to three decimal places. Currency membership and the workspace match are enforced by the future server.
Provider is an ASCII slug normalized to lowercase; transaction ID is an opaque case-sensitive non-card reference.
Vehicle codes support letters/digits and dot/underscore/hyphen, including Arabic letters. Unsupported existing
codes require deliberate mapping, not guessing. Leading/trailing whitespace in data fields is rejected, not trimmed.
Vehicle codes are limited to BMP characters. Twelve or more decimal digits in an identifier, even scattered, are conservatively rejected;
some genuine references will need an alternative non-card identifier. This is not general card-number detection.
Raw card statements containing PANs, credentials or payment authorization data must not be supplied.
Errors report a logical data row and field, not the imported value. No upload, persistence or match happens in 01A.
Server validation, safe audit/log configuration, retention, transactional deduplication and explicit review
are mandatory before the feature is enabled. Preserve numeric text until exact server decimal conversion.

## Quality gates / شروط اعتماد كل خطوة

Follow the GhaylStack discipline: isolated draft PR; pinned dependencies; documented scope and licenses;
reproducible tests, actual runtime acceptance and security/privacy review; Arabic/English and responsive
UI; rollback or migration rehearsal where applicable; exact commit and CI receipts. Do not mark a step
accepted on unit tests alone. No main merge or public release without the relevant gates and owner authorization.
Notify the owner in Arabic after a completed step with the evidence, limitations and next step; do not confuse
a passing subtask with completion of the whole step.
