# Delivery status — 2026-12-05

**Status: private release candidate; local acceptance completed with the evidence and limits below. The final hosted candidate CI run and target-environment acceptance remain pending. No public release has occurred.**

**الحالة:** نسخة مرشحة خاصة اجتازت التحقق المحلي الموضح أدناه. لا يزال تشغيل CI المستضاف النهائي، وتجهيز بيئة النشر والتحقق من الاستعادة والبريد والتخزين، معلّقًا. المستودع خاص ولم يُنشر إصدار عام.

## Foundation and visibility

- Generated from GhaylStack v1.0.1 at the source commit recorded in [UPSTREAM.md](../UPSTREAM.md).
- Repository: [GhaylStack/ghayl-fleet](https://github.com/GhaylStack/ghayl-fleet), **private** at this delivery checkpoint.
- Product scope: individual owners, small teams, businesses and institutions; Arabic and English.
- Final release commit/tag and hosted CI outcome must be recorded after the candidate is uploaded and its hosted run finishes. Local results do not stand in for that run.

## Recorded acceptance evidence

| Workstream | Actual result | Scope and limits |
|---|---|---|
| API and DbMigrator | Release builds succeeded with **0 warnings and 0 errors** | These are the API and migrator build results; no target deployment is implied. |
| Fleet test suite | **46 passed, 0 failed, 0 skipped** in the real PostgreSQL test environment | 16 persistence tests, 27 rules/localization cases, 2 model tests and 1 authorization test. Rule/model cases are distinct from database persistence cases. |
| Live HTTP API acceptance | **27 checks passed**, `passed: true`, `failure: null` | Explicit migrations, real authentication and disposable PostgreSQL with synthetic records. Recorded on 2026-12-05; exact completion time is retained in the [sanitized API acceptance result](acceptance/live-api.json). |
| Admin | Full browser invocation **262 passed**, followed by **2 new focused tests passed**; final build succeeded | Final lint: **0 errors, 8 inherited warnings**. The focused additions are separate from the full invocation. |
| Dashboard | Full local invocation **398/403 passed**, then all five failures investigated and affected cases passed in targeted follow-ups | Final build succeeded; lint: **0 errors, 12 inherited warnings**. This is **not a single 403/403 run**. See the exact invocation history in [Dashboard verification](marketing/dashboard-verification.md). |
| Runtime dependencies | `npm audit --omit=dev`: **0 vulnerabilities** for both web clients at this checkpoint | Production dependency audit only; not a claim about all development dependencies or a complete security certification. |
| Product site | **24 layout cases passed**, plus additional **320px** checks | Arabic/English, dark/light, two pages, 360/768/1440px; local assets, interaction checks and no external page requests. See [claims review](marketing/claims-review.md). |

### What the live API run established

The 27 checks exercised fresh PostgreSQL migrations/root seed, API liveness, rejection of unauthenticated requests, real administrator login, personal settings without mandatory approval/driver assignment, vehicle persistence, stale revisions, Arabic conflict responses, concurrent booking exclusion, a persisted schedule/start/complete journey, failed-inspection work-order creation, unsafe allocation rejection, concurrent stock protection, invalid import preview without partial writes, scoped CSV export, actual-record summary/report output, and a separately provisioned tenant.

The second-tenant checks verified independent authentication, list/detail isolation, JWT tenant precedence over a conflicting header, and prevention of cross-tenant disclosure or writes. The header-conflict write remained in the authenticated tenant. These checks do not certify every possible authorization or deployment scenario.

The 46-test Fleet suite additionally covers scoped search/report/export/detail, driver conflicts, concurrent revisions, blocking maintenance, configurable approvals, temporary assignments, service thresholds, fuel history/currency rules, repeated-midnight reporting, EV fuel rejection, model isolation and localization. Test sources are in [Fleet.Tests](../src/Tests/Fleet.Tests).

### Browser and demonstration boundaries

Dashboard browser tests render the real React interface with intercepted synthetic API fixtures. Backend persistence is evidenced separately by the PostgreSQL suite and live HTTP run. Product-site illustrations and application screenshots are labelled synthetic; they are not images of customer data or a deployed production service. Browser coverage is focused verification, not a complete accessibility, device or cross-browser certification.

## Remaining release gates

- [ ] Record the final candidate commit and obtain a successful **full hosted CI run** for that candidate; append its URL and outcome here.
- [ ] Deploy the reviewed candidate to the actual target environment and repeat the relevant authentication, tenant, operational and client acceptance journeys there.
- [ ] Configure production secrets, TLS, allowed origins, authentication and initial-account rotation; exclude development credentials/data.
- [ ] Configure real SMTP and confirm delivery; local Mailpit does not establish delivery to users.
- [ ] Configure storage credentials, access policies, persistence and private-file behavior in the target environment.
- [ ] Perform and document an isolated database/object-storage **restore drill**, including tenant boundaries and required data-protection material.
- [ ] Confirm monitoring, retention, recovery and upgrade procedures for that environment using [OPERATIONS.md](OPERATIONS.md).
- [ ] Record any approved public destination and publication decision before changing repository/site visibility, indexing or release status.

AI assistance, live telematics, offline inspection sync, production native apps, recurring work-order automation and EV charging in kWh retain the limits in [feature status](marketing/feature-status.md). Recorded fuel/work-order costs are not full ownership-cost accounting. Continue with the [release checklist](marketing/release-checklist.md); completed local checks and pending operational gates remain separate.
