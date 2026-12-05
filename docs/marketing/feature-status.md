# Feature status / حالة المزايا

**Snapshot: 2026-12-05. Visibility: private.** The original core has the baseline evidence below. The current competitive extension adds recurring work orders, vehicle expenses, warranty records and recorded-cost summaries; its combined Fleet/PostgreSQL suite passed **75 tests, zero failures and zero skipped tests**. Guided setup, reusable CSV mappings, the extended interface and full source-download/restore acceptance are being completed separately. No public release has occurred.

**الحالة:** المستودع خاص مؤقتًا. اجتاز الأساس السابق اختبارات الخادم والواجهات، واجتاز الخادم الموسع حاليًا **75 اختبارًا على PostgreSQL فعلي دون فشل أو تخطٍّ**، منها 13 للمصروفات والضمانات والتكلفة. يجري استكمال الواجهات والتهيئة الموجّهة وربط أعمدة CSV وقبول التثبيت والاستعادة. لا تعني هذه النتائج إتاحة خدمة إنتاجية للعامة.

## Current extension evidence

- Fleet/contracts/migrations/tests builds retain compiler/analyzer checks and completed with **0 warnings / 0 errors**.
- The current combined Fleet suite passed **75/75** against explicit migrations in disposable PostgreSQL. This includes **13 finance facts**, recurring-rule cases, and the model/snapshot check for **16 tenant-aware entities**. [Competitive backend evidence](../acceptance/competitive-backend.json).
- Finance coverage includes real persistence, amount/currency/date validation, owner versus temporary access, tenant/unit visibility before pagination, revision races, correct cost components, null distance ratios, repeated local midnight, live warranty bounds and composite foreign keys.
- These results do not establish the final installed Production browser journey or restore drill. Their exact candidate, environment and outcome remain in [Delivery status](../DELIVERY-STATUS.md).

## Earlier core baseline evidence

These figures describe the earlier core candidates recorded in the linked evidence. They are not substituted for full validation of the additions above.

- Complete solution on GitHub: Release build with **0 warnings / 0 errors**, and **2,511 tests passed without failures or skips**. [Backend evidence](../acceptance/hosted-backend.json).
- Earlier Fleet suite in the real PostgreSQL test environment: **46 passed, zero skipped** — 16 persistence, 27 rules/localization, 2 model and 1 authorization. The extension's current suite is the separate 75-test result above.
- Real HTTP API: **27 checks passed** with explicit migrations, authentication and synthetic records in disposable PostgreSQL; the [sanitized acceptance result](../acceptance/live-api.json) records the exact run.
- Admin: final hosted full suite **264 passed**; build succeeded and lint has 0 errors / 8 inherited warnings.
- Dashboard: final hosted full suite **403 passed**; build succeeded and lint has 0 errors / 12 inherited warnings. Earlier local failures and targeted corrections remain in the [exact Dashboard record](dashboard-verification.md).
- Actual Dashboard, API and PostgreSQL: **33 checks passed** without intercepted API responses or injected authentication. The real UI persisted a vehicle, completed a 25 km journey, recorded OMR 2.100 fuel cost, and saved Arabic preference. [Actual-browser acceptance](../acceptance/real-dashboard.md).
- Both clients: `npm audit --omit=dev` reports **0 runtime vulnerabilities** at this checkpoint.
- Static product site: **24 passing layout cases plus 320px checks**. [Review and limits](claims-review.md).

[Delivery status](../DELIVERY-STATUS.md) records code commits, job URLs and remaining gates. The earlier backend result remained applicable to its catalog-only Admin correction; that does not cover the later backend extension automatically. Browser regression suites use API fixtures; the earlier 33-check actual-browser journey and 27-check HTTP acceptance use the real API and PostgreSQL.

## Implemented scope and evidence boundaries

| Area / المجال | Current release scope / نطاق النسخة | Recorded evidence / remaining acceptance focus |
|---|---|---|
| Workspace / مساحة العمل | Personal, team and organization modes; configurable approval/driver requirements; currency, time zone and units | Live personal-settings persistence and independent-tenant checks passed; source, browser and suite coverage support the other settings. Validate deployed roles/configuration. |
| Guided setup / التهيئة الموجّهة | Saves operational settings through Fleet's API, with a browser-local progress/checkpoint per tenant/user | Interface implementation/acceptance in progress. It does not provision tenants, grant permissions or synchronize progress across devices. |
| Vehicles / المركبات | Identity, kind, ownership, readings, technical state, expiry dates and organizational ownership | Live persistence, stale-revision rejection and tenant isolation passed; persistence tests cover scoped access and concurrent edits. |
| Drivers / السائقون | Details, license categories/expiry and active status | Rules/persistence coverage includes eligibility and cross-vehicle driver conflicts; targeted browser checks cover eligible selectors. |
| Trips / المهام | Create, approve when required, schedule, start, complete and cancel | Live schedule/start/complete and concurrent booking exclusion passed; rules/persistence tests cover configurable approval, eligibility and state/revision safeguards. |
| Assignments / التخصيصات | Organizational vehicle assignments and returns | Persistence coverage verifies ownership versus beneficiary access and limits temporary access to the assignment period. |
| Work orders / أوامر العمل | Create/start/complete/cancel; blocking state, costs and readings | Live failed-inspection linkage and unsafe allocation rejection passed; persistence cases cover safety confirmation and multiple blocking orders. |
| Inspections / الفحوص | Checklist results, failure follow-up and linked work orders | Live failed inspection creates a linked work order; rules/persistence cases cover failure notes and safety restrictions. |
| Service plans / خطط الصيانة | One-shot date, odometer or engine-hour due thresholds and completion | Existing persistence coverage exercises all three threshold types. Recurring generation is the separate rules resource below. |
| Recurring maintenance / الصيانة المتكررة | Day/km/hour intervals, initial due bounds, pause/resume, real generated work orders and completion-based next cycles | Implemented server; included in the 75-test PostgreSQL suite. Registered job runs every five minutes when job infrastructure is running, only for active/unexpired tenants. No automatic physical repair or telemetry is implied. |
| Fuel / الوقود | Dated liquid-fuel entries, volume, cost and odometer readings | Persistence cases cover reading order, cost reports, currency restrictions and rejection of electric-vehicle fuel records. Charging kWh is unsupported. |
| Parts / القطع | Parts and receipts, issue, return and adjustment | Real HTTP and persistence concurrency checks reject stock overdraw. Validate deployed permissions and actual operational inputs. |
| Expenses / المصروفات | Insurance, registration, tolls, parking, lease, acquisition and other final amounts with date/currency/vendor/reference/notes and revision edits | Implemented server; 13 finance facts are part of current PostgreSQL evidence. Owner-level Manage scope, currency locking and nonfuture local dates are enforced. No calculated tax or depreciation. |
| Warranties / الضمانات | Vehicle/part policies, provider/reference/notes, date/km bounds, four computed states and explicit warnings | Implemented server with scope and boundary tests. A part odometer bound needs an associated vehicle. States do not establish provider coverage or approve a claim. |
| Reports / التقارير | Fuel + completed work-order actual totals + additional expenses, with category/vehicle breakdown and recorded-trip distance | Current finance tests verify scope, local dates and no duplicate stock/estimate costs. Cost/km is null without distance. This remains recorded-cost reporting, not full TCO. |
| CSV / تبادل البيانات | Existing vehicle review/server validation/import/export; reusable source-column mapping is being added | Earlier live core acceptance covers preview/atomic import/export. Mapping UI acceptance is in progress: UTF-8, 1 MB/500 rows, local tenant/user column mapping only; no CSV rows, cloud registry or cross-device sync. |
| QR / رمز المركبة | Shortcut to an authenticated vehicle record | Protected route/source and browser coverage; QR grants no access. Actual printed-label/device scan acceptance is a target-environment step. |
| Web UX / تجربة الويب | Arabic/English, RTL/LTR, light/dark and responsive layouts | Earlier Admin/Dashboard results are baseline evidence. Extended resource pages, setup and mapping flows require their own current fixture and installed-browser results. |
| Product site / الصفحة | Static bilingual landing, illustrative tour and setup guide | 24 layout cases plus 320px checks passed, including local assets and interactions. No public site deployment or accessibility certification is implied. |

## Explicitly separate capabilities

| Capability | Status | Public-copy rule |
|---|---|---|
| Ghayl AI sourced search/summaries | Planned optional integration; not connected | Say “planned” or “integration in preparation.” Do not demonstrate synthetic answers as real output. |
| GPS/live map/OBD/CAN telemetry | Not connected; provider/device integration required | Do not say “live tracking,” “automatic diagnostics” or “automatic odometer sync.” |
| Native mobile application | Inherited experimental foundation | Do not claim published iOS/Android applications or store availability. Responsive web and native mobile are different deliverables. |
| Offline inspection synchronization | Future idea | Do not claim offline support until actual persistence/conflict/retry tests pass. |
| Automated recurring work orders | Implemented server with current PostgreSQL verification; deployed job/browser acceptance tracked separately | Explain enabled rules, one active occurrence, completion-based advancement and the actual worker dependency. Do not imply autonomous maintenance or guaranteed timing. |
| EV charging sessions and kWh costs | Not implemented | Electric vehicles can use records, tasks and maintenance. Fuel entries are liquid-fuel records and are rejected for electric vehicles. Do not relabel litres as kWh or advertise charging-cost reports. |
| Full TCO/accounting | Outside current scope | Recorded fuel, work-order and additional costs do not provide depreciation, financing schedules, currency conversion, tax accounting or complete ownership valuation. |
| Routing/traffic/maps/fuel cards | Separate integrations | Do not imply provider agreements, coverage, subscriptions or live data. |

## Truthful demonstration rules

- The site illustration uses fictional sample data and is labelled in both languages. It is not an application screenshot or live environment.
- Use real application screenshots only from an isolated sample workspace, with no personal/customer data or secrets visible.
- Keep noindex on the private draft. Noindex is not access control; the repository and any preview hosting must remain private.
- Do not add adoption counts, uptime promises, savings percentages, response-time guarantees, certifications or customer logos without a verifiable basis.
- When a release is tested, record the commit, environment, results and limitations in the release evidence. Then update this matrix and the landing-page status together.

## Implementation references

- [Fleet API contract](../../src/Modules/Fleet/API-CONTRACT.md)
- [C# contracts](../../src/Modules/Fleet/Modules.Fleet.Contracts/FleetContracts.cs)
- [Finance/warranty contracts](../../src/Modules/Fleet/Modules.Fleet.Contracts/FleetFinanceContracts.cs)
- [Recurring maintenance contracts](../../src/Modules/Fleet/Modules.Fleet.Contracts/FleetAutomationContracts.cs)
- [Static site guide](../../site/README.md)
- [Release checklist](release-checklist.md)

These references describe the private codebase; they are not public documentation URLs.
