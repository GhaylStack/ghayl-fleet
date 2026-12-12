# Ghayl Fleet v1.1.0 · نطاق التسليم

The current distribution covers the web application and server. See [release changes](../CHANGELOG.md), [installation](FIRST-RUN.md), [support limits](../KNOWN-LIMITATIONS.md) and [recovery](OPERATIONS.md#backups). Hardware and provider tests with missing prerequisites are deferred separately from this scope.

تشمل الحزمة الحالية تطبيق الويب والخادم. راجع [سجل التغييرات](../CHANGELOG.md) و[التثبيت](FIRST-RUN.md) و[حدود الدعم](../KNOWN-LIMITATIONS.md) و[الاستعادة](OPERATIONS.md#backups). فحوص الأجهزة والمزوّدين غير المتاحة مؤجلة لعدم توفر متطلباتها.

[Acceptance · سجل القبول](acceptance/v1.1.0.md) · [Feature status · حالة المزايا](marketing/feature-status.md) · [Optional setup · الإعداد الاختياري](integrations/README.md)

Local fuel-card review and cost tracing use Fleet records. Road estimates need the Mutrah graph and explicit tenant approval. Device reads and local AI selection are opt-in. Mobile delivery is source only.

تستخدم مطابقة بطاقات الوقود وتتبع التكاليف سجلات فليت. يتطلب تقدير الطرق خريطة مطرح وتفعيلًا لمساحات العمل المحددة. قراءة الأجهزة واختيار الأدلة بالذكاء الاصطناعي المحلي اختياريان. تتضمن الحزمة مصدر الجوال فقط.

---

## Historical records · السجلات السابقة

Each result and visibility statement below applies only to its dated revision. The current support policy is above.

تخص كل نتيجة وعبارة عن حالة النشر أدناه مرجعها المؤرّخ فقط. ترد سياسة الدعم الحالية أعلاه.

### Delivery status — 2026-12-05

**Status: private release candidate. The first complete Linux source-ZIP / Production Docker Compose installation, 150-check real-browser workflow and isolated default-database/object/Valkey restore have now passed on a verified PR candidate. The new multi-database recovery extension and final integrated main/target environment still require independent acceptance. No public release has occurred.**

**الحالة:** نسخة مرشحة خاصة تتضمن الصيانة المتكررة والمصروفات والضمانات والإعداد الموجّه وملفات CSV. اجتاز الإصدار المرشح اختبار التثبيت من ZIP على Linux/Docker و150 تحققًا حقيقيًا عبر المتصفح، واستعادة قاعدة البيانات الافتراضية والملفات ومفاتيح الحماية إلى بيئة معزولة. لا تزال استعادة قواعد متعددة واختبارات الإصدار النهائي وبيئة الإنتاج مستقلة وغير معتمدة. المستودع خاص ولم يُنشر إصدار عام.

### Foundation and visibility

- Generated from GhaylStack v1.0.1 at the source commit recorded in [UPSTREAM.md](../UPSTREAM.md).
- Repository: [GhaylStack/ghayl-fleet](https://github.com/GhaylStack/ghayl-fleet), **private** at this delivery checkpoint.
- Product scope: individual owners, small teams, businesses and institutions; Arabic and English.
- Earlier validated baseline: `ef4395018e464b0d45c51b176a1abcd1cbbf8d24`, with [all applicable code jobs successful](https://github.com/GhaylStack/ghayl-fleet/actions/runs/47513939714). The current competitive package extends that baseline; it is tracked separately below. No public tag or release was created.

### Competitive operations package

The current package adds recurring preventive rules, the real five-minute scheduler, duplicate-safe work orders, completion-based next thresholds, vehicle expenses, vehicle/component warranties, recorded-cost summaries, guided setup and reusable CSV column mappings. Workspaces and operational records persist through the API. Saved CSV mappings contain column names and mappings in the current browser, scoped by user and workspace; they do not store CSV rows or synchronize between devices.

| Current evidence | Result | Scope |
|---|---|---|
| Fleet module, migrations, test executable, API and DbMigrator | Release builds: **0 warnings, 0 errors** | Local pinned toolchain; no dependency changes |
| Fleet suite on PostgreSQL | **75 passed, 0 failed, 0 skipped** | Previous 46 + automation 15 + finance 13 + operation-scoped picker 1; includes the explicit four-table migration and 16-entity model snapshot |
| Live HTTP regression | **27 checks passed** after fresh migrations | Actual API and PostgreSQL in a disposable Development configuration; preserves existing operations and tenant boundaries |
| Competitive browser acceptance | **150 checks passed across 20 real UI stages** | Actual Admin/Dashboard and API/PostgreSQL persistence; verified on PR #1's installed Linux candidate; 360px Arabic RTL and role scoping included |
| Downloaded Production Compose, S3, SMTP and isolated restore | **76 installed-API checks and 10 recovery checks passed** | Clean ZIP and real Production Compose, local Mailpit only, one default database, RustFS and Valkey/Data Protection; multi-DB and target hosting separate |

[Sanitized local evidence](acceptance/competitive-backend.json) records the exact test names, result counts, HTTP check names and hashes of the tested Fleet/migration source. It is distinct from the broader historical platform totals below. Recorded costs combine fuel, completed work-order actual cost and additional expenses; they are not depreciation, residual-value modelling or full accounting.

### Full downloaded-installation acceptance — first passing candidate (2026-12-05)

[GitHub Actions run 47525768732](https://github.com/GhaylStack/ghayl-fleet/actions/runs/47525768732) succeeded against the private PR source `dac53892e34201d61b6c10d7f15d750c5890a830` (downloaded source-archive SHA `d77f22ca51f1e832b05b8c3b26abc04c57076777`). The checked archive contained **3,103 source files**, with no existing build/runtime data; Docker built its images and started an actual Production-configured API, Admin, Dashboard, PostgreSQL, RustFS and Valkey, with local Mailpit SMTP.

**Result:** **76 installed API checks**, **150 real Admin/Dashboard browser checks across 20 stages**, and **10 isolated recovery checks**, all passed. Actual user-interface flows exercised tenant provisioning, identity and role isolation, trips, fuel, inspection safety, stock, recurring maintenance, CSV import/mapping, vehicle expenses, warranties, recorded costs and mobile-width Arabic RTL. Backup/recovery restored the default database, RustFS files and Valkey Data Protection material to new Compose volumes, verified tenant login/private files/pre-backup reset token and repeated the migrator. The disposable source and restore environments were cleaned up.

[Sanitized durable acceptance manifest](acceptance/installed-zip-20261205.json) preserves the run, exact source identifiers and count breakdown after GitHub's detailed artifact expires (2026-12-12). This **does not** validate a second physical database, an external tenant-database server, real Windows Docker Desktop install, external SMTP/TLS or customer deployment; [multi-database recovery](https://github.com/GhaylStack/ghayl-fleet/pull/8) is being tested separately. The passing PR repair was merged as `dbe3a38a53a7d07f32d2b44d3b0316d70be17f58`; combined `main` and production acceptance remain distinct gates.

### Verified multi-database candidate — 2026-12-06

[PR #8](https://github.com/GhaylStack/ghayl-fleet/pull/8) passed both [code CI](https://github.com/GhaylStack/ghayl-fleet/actions/runs/47689226490) and [downloaded installation CI](https://github.com/GhaylStack/ghayl-fleet/actions/runs/47689226476). The latter used PR head `b1bd3ae5b461201f103b0bb596f56adc8b0ebfa2`, downloading the tested merge source `7e84d460a3e620d7831527ccfd44701d2895eebf` (3,108 files). The final gate reported 7 startup, 76 installed API, 150 real-browser and 12 isolated recovery checks, all passing. The recovery covered two local application databases (including a second physical database with a synthetic marker), RustFS and Valkey/Data Protection, followed by verified authentication, files and repeat migration. [Durable sanitized evidence](acceptance/installed-multidb-20261206.json) records the exact log-backed result; the detailed artifact expires on 2026-12-13.

اجتاز طلب الدمج #8 اختبار استعادة قاعدتي بيانات محليتين وملفات RustFS ومفاتيح الحماية، مع 12 تحققًا للاستعادة و150 تحققًا فعليًا من الواجهات. النتيجة تخص النسخة المرشحة المختبرة، وليست اعتمادًا لفرع main النهائي أو لقواعد بيانات خارجية.

**Separate Windows gate:** [PR #12](https://github.com/GhaylStack/ghayl-fleet/pull/12) passed its [Windows fake-Docker launcher contract](https://github.com/GhaylStack/ghayl-fleet/actions/runs/47690991355/job/146213333193), including refusal of unsafe inherited Compose settings. This is not a real Docker Desktop installation. On a disposable Windows host with Docker Desktop in Linux-container mode, the integrated candidate must still be downloaded as a fresh ZIP, run via `run-local.cmd`, checked for successful migration and health, and exercised through Admin/Dashboard with synthetic data. Re-run `run-local.cmd -NoBuild` and verify that configuration and records persist; check loopback bindings, Arabic/English, private files, and isolated restoration. Record the exact commit, engine/Compose versions and sanitized results. Do not use production data or delete existing volumes.

**Release gates remain open:** all three draft changes (#8, #11 and #12) require integration and exact-candidate verification. External tenant servers, target TLS/SMTP, operational monitoring and actual Windows startup remain unproven.

### Latest passing hosted source verification (2026-12-05)

The following is **newer than the earlier 2,511/403 baseline**. The entire relevant code suite completed successfully in [Fleet acceptance run 47526409651](https://github.com/GhaylStack/ghayl-fleet/actions/runs/47526409651), on tested PR source `4d818b4eb904165778705aeeb3e0c13baeca31b0`, before its reviewed squash merge `650f7e7388ef78da6ad2c4ff8636f35bc2ddef3b`. The resulting `main` commit triggers its own CI; these numbers describe the exact earlier tested PR source, not an unobserved later deployment.

| Hosted suite | Verified result | Immutable GitHub evidence |
|---|---|---|
| Complete .NET solution and PostgreSQL | **2,540 passed, 0 failed, 0 skipped**, 19 test assemblies | [Backend job](https://github.com/GhaylStack/ghayl-fleet/actions/runs/47526409651/job/145693951329) |
| Fleet module (included in backend total) | **75 passed** | Fleet.Tests.dll in the same backend job |
| Live HTTP regression (not additional unit tests) | **27 checks**, with separate disposable API database | Same backend job's acceptance step |
| Dashboard | **418 Playwright tests passed**, lint and build successful | [Dashboard job](https://github.com/GhaylStack/ghayl-fleet/actions/runs/47526409651/job/145693951350) |
| Admin | **264 Playwright tests passed**, lint and build successful | [Admin job](https://github.com/GhaylStack/ghayl-fleet/actions/runs/47526409651/job/145693951369) |
| Windows one-command launcher | **Fake-Docker PowerShell contract passed** | [Windows job](https://github.com/GhaylStack/ghayl-fleet/actions/runs/47526409651/job/145693951407); no real Windows engine/installation proven |

The back-end total includes the 75 Fleet tests and must not be inflated by adding it a second time. The UI suites exercise fixtures; the real deployed-Compose/browser journey and isolated recovery run separately. A passing mock-Docker Windows contract is **not** proof that Windows Docker Desktop, the installed software and a public production endpoint have been accepted. The [current install/restore workflow](https://github.com/GhaylStack/ghayl-fleet/actions/workflows/install-acceptance.yml) must pass for the exact proposed release before publication.

### Earlier hosted baseline validation

| Scope | Result | Immutable evidence |
|---|---|---|
| Complete .NET solution | Release build: **0 warnings, 0 errors**; **2,511 passed, 0 failed, 0 skipped** across 19 test assemblies | [Backend job](https://github.com/GhaylStack/ghayl-fleet/actions/runs/47506398884/job/145631573395) at `3a4482e11572ce4c401b74fa5fea72087e4a22ad`; [recorded suite counts](acceptance/hosted-backend.json) |
| Fleet within that solution | **46 passed**, including real PostgreSQL persistence | Included in the 2,511 total, not additional tests |
| Real HTTP API on the hosted runner | **27 checks passed** after explicit migrations in a separate PostgreSQL database | Same successful backend job; private artifact contains 19 TRX reports and the API evidence JSON |
| Admin | **264 passed**, build and lint successful | [Admin job](https://github.com/GhaylStack/ghayl-fleet/actions/runs/47507010583/job/145635025146) at `1ddcbb3a76be5877ac1fa9c4e6f5249eb933e94d` |
| Dashboard | **403 passed**, build and lint successful | [Dashboard job](https://github.com/GhaylStack/ghayl-fleet/actions/runs/47507010583/job/145635025128) at the same candidate; [web evidence](acceptance/hosted-web.json) |
| Latest code workflow | **Success** | [Fleet acceptance run 3](https://github.com/GhaylStack/ghayl-fleet/actions/runs/47507010583) |

The final code correction added missing Portuguese Admin permission labels. An exact Git-blob/mode manifest comparison confirmed that this one catalog was the only change after the successful backend candidate. The newer workflow therefore reran both clients and correctly skipped the unchanged backend. The previous workflow's backend and Dashboard jobs passed, while its Admin job exposed the catalog omission; the subsequent complete Admin run passed after the correction. This is validation of unchanged backend source plus the final client source, not a claim that every job ran again in one invocation.

The backend's private CI artifact has a seven-day retention period; the sanitized counts and check names remain committed in this repository. Client regression suites use fixtures; the separate actual-browser journey below checks live persistence. Lint retains 8 inherited Admin warnings and 12 inherited Dashboard warnings, with no errors.

### Local acceptance evidence

| Workstream | Actual result | Scope and limits |
|---|---|---|
| API and DbMigrator | Release builds succeeded with **0 warnings and 0 errors** | These are the API and migrator build results; no target deployment is implied. |
| Fleet test suite | **46 passed, 0 failed, 0 skipped** in the real PostgreSQL test environment | 16 persistence tests, 27 rules/localization cases, 2 model tests and 1 authorization test. Rule/model cases are distinct from database persistence cases. |
| Live HTTP API acceptance | **27 checks passed**, `passed: true`, `failure: null` | Explicit migrations, real authentication and disposable PostgreSQL with synthetic records. Recorded on 2026-12-05; exact completion time is retained in the [sanitized API acceptance result](acceptance/live-api.json). |
| Actual Dashboard + API + PostgreSQL | **33 checks passed**, including seven Fleet writes through the actual UI | Real sign-in, tenant context, settings, vehicle reload, full trip lifecycle, fuel and report reconciliation, Arabic and 360px RTL. No intercepted API responses or injected authentication state. [Journey and scope](acceptance/real-dashboard.md). |
| Admin | Full browser invocation **262 passed**, followed by **2 new focused tests passed**; final build succeeded | Final lint: **0 errors, 8 inherited warnings**. The focused additions are separate from the full invocation. |
| Dashboard | Full local invocation **398/403 passed**, then all five failures investigated and affected cases passed in targeted follow-ups | Final build succeeded; lint: **0 errors, 12 inherited warnings**. This is **not a single 403/403 run**. See the exact invocation history in [Dashboard verification](marketing/dashboard-verification.md). |
| Runtime dependencies | `npm audit --omit=dev`: **0 vulnerabilities** for both web clients at this checkpoint | Production dependency audit only; not a claim about all development dependencies or a complete security certification. |
| Product site | **24 layout cases passed**, plus additional **320px** checks | Arabic/English, dark/light, two pages, 360/768/1440px; local assets, interaction checks and no external page requests. See [claims review](marketing/claims-review.md). |

### What the live API run established

The 27 checks exercised fresh PostgreSQL migrations/root seed, API liveness, rejection of unauthenticated requests, real administrator login, personal settings without mandatory approval/driver assignment, vehicle persistence, stale revisions, Arabic conflict responses, concurrent booking exclusion, a persisted schedule/start/complete journey, failed-inspection work-order creation, unsafe allocation rejection, concurrent stock protection, invalid import preview without partial writes, scoped CSV export, actual-record summary/report output, and a separately provisioned tenant.

The second-tenant checks verified independent authentication, list/detail isolation, JWT tenant precedence over a conflicting header, and prevention of cross-tenant disclosure or writes. The header-conflict write remained in the authenticated tenant. These checks do not certify every possible authorization or deployment scenario.

The 46-test Fleet suite additionally covers scoped search/report/export/detail, driver conflicts, concurrent revisions, blocking maintenance, configurable approvals, temporary assignments, service thresholds, fuel history/currency rules, repeated-midnight reporting, EV fuel rejection, model isolation and localization. Test sources are in [Fleet.Tests](../src/Tests/Fleet.Tests).

### Browser and demonstration boundaries

The automated Dashboard regression suite renders the real React interface with intercepted synthetic API fixtures. A separate **33-check actual browser journey** connects the production Dashboard bundle to the Release API and disposable PostgreSQL, without interception. It observed 185 API responses and seven Fleet writes; its only rejected response was the expected root SuperAdmin login denial. The resulting report reconciled 25 km and OMR 2.100. The [sanitized result](acceptance/real-dashboard.json) records the checks and scope.

The real integration journey used a local Development API configuration, and its infrastructure was removed afterward. Product-site illustrations, mocked screenshots and real-server synthetic-workspace screenshots are identified separately in [previews](marketing/previews/README.md). None shows customer data or an operational production service. Browser coverage is focused verification, not a complete accessibility, device or cross-browser certification.

### Remaining release gates

- [x] Record successful hosted validation for all delivered code areas, the final candidate commit and immutable job URLs; verify that the backend source is unchanged across the client-only correction.
- [ ] Deploy the reviewed candidate to the actual target environment and repeat the relevant authentication, tenant, operational and client acceptance journeys there.
- [ ] Configure production secrets, TLS, allowed origins, authentication and initial-account rotation; exclude development credentials/data.
- [ ] Configure real SMTP and confirm delivery; local Mailpit does not establish delivery to users.
- [ ] Configure storage credentials, access policies, persistence and private-file behavior in the target environment.
- [x] Perform a **disposable, single-database** isolated PostgreSQL/RustFS/Valkey restore on the tested PR #1 Linux candidate, including authentication and Data Protection; [passing run](https://github.com/GhaylStack/ghayl-fleet/actions/runs/47525768732).
- [ ] Complete and document the **multi-database and actual target-environment** restore drill, including external tenant databases when used, tenant boundaries and required Data Protection material.
- [ ] Confirm monitoring, retention, recovery and upgrade procedures for that environment using [OPERATIONS.md](OPERATIONS.md).
- [ ] Record any approved public destination and publication decision before changing repository/site visibility, indexing or release status.

AI assistance, live telematics, offline inspection sync, production native apps and EV charging in kWh retain the limits in [feature status](marketing/feature-status.md). Recorded fuel, completed-work-order and expense costs do not include depreciation or full ownership-cost accounting. Continue with the [release checklist](marketing/release-checklist.md); completed local checks and pending operational gates remain separate.
