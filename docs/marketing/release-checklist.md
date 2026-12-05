# Release readiness / جاهزية الإطلاق

**Checkpoint: 2026-12-05. State: private release candidate.** Checked items below describe recorded local and hosted evidence. Unchecked operational items remain open. Hosted code validation is complete; there is no public release.

**الحالة الحالية:** نسخة مرشحة خاصة. البنود المحددة تستند إلى نتائج محلية وفحوص GitHub فعلية. يبقى النشر والاستعادة والبريد والتخزين في البيئة المستهدفة بحاجة إلى تحقق.

## Product and claim review

- [x] Review the product for individuals, teams and organizations without imposing a mandatory TMS-only process; personal settings persisted through the live API.
- [x] Keep AI, live telematics, native mobile, offline sync and other pending capabilities labelled with their real status.
- [x] State that electric vehicles support core records/tasks/maintenance while fuel entries are liquid only and charging kWh is unsupported.
- [x] Review marketing text against source and recorded acceptance; remove unsupported VIN, direct file/notification integration, full TCO and automatic recurrence implications.
- [x] Label site illustrations and application fixture screenshots as synthetic; use no invented customers, savings, performance guarantees or certifications.
- [x] Record the validated code commits and reconcile the hosted results with [feature status](feature-status.md). No public release tag was created.

## Recorded application evidence

- [x] API and DbMigrator Release builds succeeded with 0 warnings / 0 errors.
- [x] Fleet suite completed in the real PostgreSQL test environment: **46 passed, 0 failed, 0 skipped** (16 persistence, 27 rules/localization, 2 model, 1 authorization).
- [x] Real HTTP API acceptance completed **27 checks**, including fresh migrations, actual authentication, vehicle persistence, stale revisions and Arabic conflict responses.
- [x] Verify concurrent overlapping bookings and stock issues through the real API; the invalid second mutation is rejected.
- [x] Verify a persisted schedule/start/complete trip, failed-inspection work-order linkage and unsafe allocation rejection through the real API.
- [x] Verify invalid import preview/no partial records, scoped CSV export, actual-record summary and completed-trip distance through the real API.
- [x] Provision a second tenant and verify independent login, list/detail isolation and JWT tenant precedence over a conflicting request header, including write isolation.
- [x] Cover organization scopes, driver conflicts, revisions, safety completion, temporary assignments, service thresholds, fuel history, report date boundaries and EV rejection in the Fleet suite.
- [x] Admin full browser invocation: **262 passed**; subsequently **2 new focused tests passed**. Final build succeeded; lint has **0 errors / 8 inherited warnings**.
- [x] Dashboard full local invocation: **398/403**, followed by investigation and targeted passes for all five failures. Final build succeeded; lint has **0 errors / 12 inherited warnings**. Preserve the exact history in [Dashboard verification](dashboard-verification.md); do not label this one 403/403 invocation.
- [x] Both web clients report **0 runtime vulnerabilities** with `npm audit --omit=dev` at this checkpoint.
- [x] Complete hosted validation: **2,511 backend tests**, **27 real HTTP checks**, **264 Admin browser tests** and **403 Dashboard browser tests**. Builds and lint succeeded. [Delivery status](../DELIVERY-STATUS.md) records exact commits/jobs and verifies unchanged backend source across the final client-only correction.
- [x] Complete a separate **33-check actual Dashboard/API/PostgreSQL journey**, including real login, saved settings, vehicle reload, full trip lifecycle, fuel/report reconciliation and Arabic RTL at 360px. [Journey and scope](../acceptance/real-dashboard.md).

## Web and static-site evidence

- [x] Record Arabic/English, dark/light and responsive browser coverage with the fixture and invocation limits stated explicitly.
- [x] Product site: **24 layout cases** passed across two pages, two languages, two themes and 360/768/1440px; additional **320px** checks passed.
- [x] Exercise site language/theme switching, local links, keyboard tabs, audience selection, mobile-menu Escape behavior and reduced motion.
- [x] Check local assets/translation keys/links and observe no external requests from the product pages.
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

The live API's [sanitized machine-readable result](../acceptance/live-api.json) records the run (`passed: true`, 27 checks, no failure, completed 2026-12-05). [Delivery status](../DELIVERY-STATUS.md) consolidates the backend, client and runtime-audit results. [Claims review](claims-review.md) records site verification and the independent review; [Dashboard verification](dashboard-verification.md) preserves its full/targeted invocation history.

The hosted CI outcome is recorded in [delivery status](../DELIVERY-STATUS.md). Append target-environment evidence when that installation is accepted. Keep commit, environment, commands, results, artifact locations, limitations and publication decision together; code validation does not replace production-environment acceptance.
