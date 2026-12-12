# Historical preview checklist · قائمة مراجعة المعاينة السابقة

This record belongs to an earlier preview. Its restrictions and feature descriptions apply only to that revision. See [v1.0.0 scope and support](../../KNOWN-LIMITATIONS.md) for the current policy.

يخص هذا السجل معاينة سابقة، وتنطبق شروطه وأوصاف مزاياه على تلك النسخة وحدها. راجع [نطاق v1.0.0 وحدود الدعم](../../KNOWN-LIMITATIONS.md) للسياسة الحالية.

**Private preview.** Historical Linux source-ZIP acceptance covers PR #1’s single-database recovery and PR #8’s two-local-database recovery. The combined R3 revision, real Windows Docker Desktop installation, external tenant databases when used, and the intended production environment still require acceptance. [Delivery evidence](../DELIVERY-STATUS.md)

**معاينة خاصة.** يشمل قبول أرشيف المصدر على Linux سابقًا استعادة قاعدة واحدة في طلب الدمج رقم 1 واستعادة قاعدتين محليتين في طلب الدمج رقم 8. لا يزال اختبار النسخة المجمّعة من R3 وتثبيت Windows فعليًا باستخدام Docker Desktop وقواعد بيانات المستأجرين الخارجية عند استخدامها وبيئة الإنتاج المستهدفة قيد الاستكمال. [أدلة التسليم](../DELIVERY-STATUS.md)

## Product and claim review

- [x] Review the product for individuals, teams and organizations without imposing a mandatory TMS-only process; personal settings persisted through the live API.
- [x] Keep AI, live telematics, native mobile, offline sync and other pending capabilities labelled with their real status.
- [x] State that electric vehicles support core records/tasks/maintenance while fuel entries are liquid only and charging kWh is unsupported.
- [x] Review marketing text against source and recorded acceptance; remove unsupported VIN, direct file/notification integration and full TCO implications. Describe the implemented recurring work orders, expenses and warranties with their actual bounds and acceptance status.
- [x] Label site illustrations and application fixture screenshots as synthetic; use no invented customers, savings, performance guarantees or certifications.
- [x] Preserve exact historical candidate references and current source-hash evidence, and reconcile their scope with [feature status](feature-status.md). No public release tag was created.

## Current competitive-extension evidence

- [x] API and DbMigrator Release builds succeeded with 0 warnings / 0 errors.
- [x] Fleet/contracts, migrations and Fleet test builds completed with compiler/analyzer checks enabled and 0 warnings / 0 errors.
- [x] The combined Fleet suite completed in real disposable PostgreSQL using explicit migrations: **75 passed, 0 failed, 0 skipped**. The total includes the existing 46 cases, 15 recurring-automation cases, 13 finance cases and 1 operation-scoped lookup case; the model/snapshot check covers 16 entities.
- [x] Repeated real HTTP API acceptance completed **27 checks** on the current server, including fresh migrations, actual authentication, vehicle persistence, stale revisions and Arabic conflict responses. This run uses the Development API configuration; it is not the full Production Compose acceptance.
- [x] Verify concurrent overlapping bookings and stock issues through the real API; the invalid second mutation is rejected.
- [x] Verify a persisted schedule/start/complete trip, failed-inspection work-order linkage and unsafe allocation rejection through the real API.
- [x] Verify invalid import preview/no partial records, scoped CSV export, actual-record summary and completed-trip distance through the real API.
- [x] Provision a second tenant and verify independent login, list/detail isolation and JWT tenant precedence over a conflicting request header, including write isolation.
- [x] Cover organization scopes, driver conflicts, revisions, safety completion, temporary assignments, service thresholds, fuel history, report date boundaries and EV rejection in the Fleet suite.
- [x] Verify recurring-rule concurrency/retries, local-day bounds, completion readings, pause/cancel behavior, retired vehicles and active/unexpired tenant processing in the PostgreSQL suite.
- [x] Verify expense persistence/validation/revisions, owner versus temporary scope, warranty bounds and four computed states, exact cost components, nullable distance ratios and composite tenant references in the PostgreSQL suite.
- [x] Complete the combined actual Admin/Dashboard/Production API browser journey on PR #1: **150 passing checks** including recurrence, finance, guided setup, mapped CSV and Arabic RTL. Saved column mapping remains browser-local; server-saved workspace settings are distinct, and no cross-device mapping synchronization is claimed. [Installed-run evidence](../acceptance/installed-zip-20261205.json).
- [x] Complete the private PR #1 source-archive Production Compose installation, real Admin-to-Dashboard journey, **76 installed API checks and 10 default-database/Valkey/RustFS recovery checks**, with no failures. [Passing run 47525768732](https://github.com/GhaylStack/ghayl-fleet/actions/runs/47525768732).
- [x] Record PR #8's two-local-database recovery, including the synthetic marker in the second physical database. [Historical receipt](../acceptance/installed-multidb-20261206.json)
- [ ] Rerun multi-database recovery and full installation acceptance on the exact combined R3 candidate, including an independently provisioned tenant database and external server if the deployment uses one.

[Current backend evidence](../acceptance/competitive-backend.json) records source hashes, build results, all 75 tests and the 27-check HTTP regression. These results establish their stated server scope; they do not replace the two unchecked end-to-end gates.

## Current hosted source gates — newer PR verification

- [x] Validate the expanded Fleet source with **2,540 backend tests across 19 assemblies**, including the 75 Fleet tests, **418 Dashboard** browser tests and **264 Admin** browser tests. All relevant code jobs passed on commit `4d818b4eb904165778705aeeb3e0c13baeca31b0` in [Fleet acceptance 47526409651](https://github.com/GhaylStack/ghayl-fleet/actions/runs/47526409651). The 75 tests are included in the backend total.
- [x] Exercise the Windows one-command launcher configuration contract with a simulated Docker CLI; verify preserved secrets, loopback-only binding and non-destructive behavior. This does **not** prove a complete Windows install with a real Docker daemon.
- [x] Obtain a passing **single-database** downloaded ZIP / Production Compose / real-browser / isolated restore run for PR #1; see [durable manifest](../acceptance/installed-zip-20261205.json).
- [ ] Obtain a passing exact-candidate install and restore run covering the tenant catalog, each tenant database, RustFS and Valkey/Data Protection. Record the combined source SHA and downloaded ZIP checksum.
- [ ] Repeat the real installation on the actual supported Windows Docker Desktop host before claiming Windows end-to-end compatibility.

The newer passing source run and the older baseline below are separate checkpoints, not a combined total. GitHub [delivery evidence](../DELIVERY-STATUS.md) records the details and repository privacy.

## Earlier core baseline evidence

These checked items remain valid records of their earlier candidates, not current full-suite acceptance of the competitive additions.

- [x] Earlier hosted validation passed **2,511 backend tests**, **27 real HTTP checks**, **264 Admin browser tests** and **403 Dashboard browser tests**. Builds and lint succeeded. [Delivery status](../DELIVERY-STATUS.md) retains the exact historical commits/jobs, including the client-only catalog correction.
- [x] Preserve the earlier local browser history: Admin 262 full plus 2 focused; Dashboard 398/403 followed by targeted passes for all five failures. The later hosted baseline was 264/264 and 403/403. [Dashboard verification](dashboard-verification.md) retains the exact invocations rather than rewriting the local result.
- [x] At that baseline, Admin lint had **0 errors / 8 inherited warnings**, Dashboard lint **0 errors / 12 inherited warnings**, and both clients' runtime dependency audits reported **0 vulnerabilities**. These are dated checks, not a promise about later dependencies.
- [x] A separate **33-check actual Dashboard/API/PostgreSQL journey** passed, including real login, saved settings, vehicle reload, a full trip lifecycle, fuel/report reconciliation and Arabic RTL at 360px. [Journey and scope](../acceptance/real-dashboard.md). It predates the extended resource/setup/mapping interface.

## Web and static-site evidence

- [x] Record Arabic/English, dark/light and responsive browser coverage with the fixture and invocation limits stated explicitly.
- [x] Updated product copy and setup guide: **8 fresh layout cases** passed across two pages, Arabic/English and **360/1440px**, with no horizontal overflow, browser errors or external requests observed. [Current static-site evidence](../acceptance/competitive-site.json).
- [x] Preserve the earlier site's **24 layout cases** across two pages, two languages, two themes and 360/768/1440px, plus additional **320px** checks, as historical evidence. The eight-case current check does not repeat that entire matrix.
- [x] Preserve the earlier interaction checks for language/theme switching, local links, keyboard tabs, audience selection, mobile-menu Escape behavior and reduced motion, with their historical scope stated in [claims review](claims-review.md).
- [x] Preserve earlier local asset/translation/link checks; keep the updated pages local and private.
- [x] Retain labelled review screenshots and distinguish real React components with API fixtures from the static illustration and from live API evidence.
- [ ] Complete target-device/printed-QR checks and any required screen-reader/browser acceptance. Existing checks are not complete WCAG or cross-browser certification.

## Target-environment operational gates

- [ ] Deploy the reviewed candidate and repeat relevant real-server client and operational journeys in the target environment.
- [ ] Configure production secrets, TLS, exact allowed origins, authentication and initial-account rotation; exclude development credentials/data.
- [ ] Configure real SMTP and verify a message reaches a test recipient. Local Mailpit is not evidence of external delivery.
- [ ] Configure storage credentials, persistence and access policies; verify private-file behavior.
- [ ] Verify target migrations and rehearse a coordinated database/object-storage restore into an isolated environment, including tenant boundaries and data-protection material.
- [ ] Confirm retention, monitoring, recovery and upgrade procedures for the actual environment against [OPERATIONS.md](../OPERATIONS.md).
- [ ] Complete distribution-specific licenses/attribution review and establish real service/legal/contact details where required by the chosen distribution model.

## Visibility and publication

- [x] Repository remains **private** at this delivery checkpoint; no public release has occurred.
- [x] Keep product-site noindex and truthful private-preview language; no public deployment URL or signup service is invented.
- [x] Reconcile setup commands with current `global.json`, client engines, AppHost and root setup instructions.
- [ ] Require access control for any private preview deployment; noindex alone is not access control.
- [ ] Record any approved real public destination before adding canonical/OG URLs, public downloads or invitations.
- [ ] Update site/indexing/release status only after the hosted and operational gates and the owner's publication decision.

## Evidence and next update

The [competitive backend result](../acceptance/competitive-backend.json) records the current 75-test PostgreSQL suite and 27-check HTTP regression; the [competitive site result](../acceptance/competitive-site.json) records the fresh eight-case site review. The earlier [live API result](../acceptance/live-api.json) remains historical baseline evidence. [Delivery status](../DELIVERY-STATUS.md) consolidates exact candidates and the current end-to-end gates. [Claims review](claims-review.md) records site verification and the independent review; [Dashboard verification](dashboard-verification.md) preserves its earlier full/targeted invocation history.

Append the final combined UI, installed Production and recovery outcomes when those runs complete, then append target-environment evidence when that installation is accepted. Keep commit or source hashes, environment, commands, results, artifact locations, limitations and publication decision together; code validation does not replace production-environment acceptance.
