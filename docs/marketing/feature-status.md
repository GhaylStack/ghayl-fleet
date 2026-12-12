# Ghayl Fleet v1.1.0 · Feature status / حالة المزايا

| Web and server | الويب والخادم |
| --- | --- |
| Workspace settings, permissions and organizational scope | إعدادات مساحة العمل والصلاحيات والنطاق التنظيمي |
| Vehicle CSV preview and import, drivers, trips, availability and booking calendar | معاينة المركبات واستيرادها من CSV والسائقون والرحلات والتوفر وتقويم الحجوزات |
| Inspections, recurring maintenance, work orders, warranties and inventory | الفحوص والصيانة الدورية وأوامر العمل والضمانات والمخزون |
| Separate fuel and EV charging records and costs | سجلات وتكاليف منفصلة للوقود والشحن الكهربائي |
| Filtered CSV, XLSX and PDF reports in Arabic and English | تقارير مصفّاة بالعربية والإنجليزية بصيغ CSV وXLSX وPDF |
| Fuel-card CSV mapping, validation, matching, undo and decision history | ربط أعمدة بطاقات الوقود والتحقق والمطابقة والتراجع وسجل القرارات |
| Cost sources by vehicle, maintenance templates and odometer outlook | مصادر تكاليف المركبة وقوالب الصيانة وتقدير بلوغ حد العدّاد |
| Authenticated vehicle QR links and direct access from alerts | روابط QR لسجل المركبة بعد تسجيل الدخول وفتح السجلات من التنبيهات |

## Optional setup and source delivery · الإعداد الاختياري وتسليم المصدر

| Scope | النطاق |
| --- | --- |
| Local OSRM estimates ordered road distance and driving time within the supplied Mutrah coverage. | يقدّر OSRM محليًا المسافة وزمن القيادة بترتيب النقاط ضمن تغطية مطرح المرفقة. |
| Approved vehicles support recent Traccar positions and read-only diagnostic imports. Speed summaries require verified driver attribution and complete coverage. | تتاح للمركبات المعتمدة مواقع Traccar الأخيرة واستيراد قراءات التشخيص فقط. تتطلب ملخصات السرعة توثيق هوية السائق واكتمال الفترة. |
| A local AI adapter may select maintenance sources. Predictive accuracy remains unverified. | يمكن لمهايئ ذكاء اصطناعي محلي اختيار مصادر الصيانة. لم تُثبت دقة التنبؤ. |
| Android and iOS source includes trip actions and offline inspection recovery. Signed builds and physical-device checks remain separate. | يشمل مصدر Android وiOS إجراءات الرحلات واستعادة الفحوص دون اتصال. يبقى التوقيع والتحقق على الأجهزة الفعلية مستقلين. |

[Acceptance · سجل القبول](../acceptance/v1.1.0.md) · [Integration setup · إعداد التكاملات](../integrations/README.md) · [Operator guide · دليل المستخدم](../OPERATOR-GUIDE.md) · [Devices, providers and support limits · حدود الدعم والأجهزة والمزوّدون](../../KNOWN-LIMITATIONS.md)

---

## Historical evidence / الأدلة السابقة

All sections below describe earlier revisions only. Their capability and publication statements reflect those revisions at the time.

تصف الأقسام التالية مراجع سابقة فقط، وتخص عبارات المزايا والنشر تلك المراجع في وقتها.

### Historical extension evidence / أدلة التوسعة السابقة

- Fleet/contracts/migrations/tests builds retained compiler/analyzer checks and completed with **0 warnings / 0 errors**.
- The combined Fleet suite recorded **75/75** against explicit migrations in disposable PostgreSQL. This includes **13 finance facts**, recurring-rule cases, and the model/snapshot check for **16 tenant-aware entities**. [Competitive backend evidence](../acceptance/competitive-backend.json)
- Finance coverage includes real persistence, amount/currency/date validation, owner versus temporary access, tenant/unit visibility before pagination, revision races, correct cost components, null distance ratios, repeated local midnight, live warranty bounds and composite foreign keys.
- PR #1 recorded a Linux Production source-ZIP installation, **150 real-browser checks** and **10 isolated recovery checks** for one database. PR #8 recorded **150 real-browser checks** and **12 isolated recovery checks** covering two local databases, RustFS and Valkey/Data Protection. In the PR #8 run, the second database held a synthetic recovery marker. Each result is scoped to its recorded revision. [PR #1 receipt](../acceptance/installed-zip-20261205.json) · [PR #8 receipt](../acceptance/installed-multidb-20261206.json)
- The later passing hosted source run recorded **2,540 backend tests** (including the 75 Fleet tests), **418 Dashboard browser tests** and **264 Admin browser tests** on `4d818b4eb904165778705aeeb3e0c13baeca31b0`. The separate Windows launcher contract used a simulated Docker CLI. [Delivery evidence](../DELIVERY-STATUS.md)

سجّلت الاختبارات السابقة 75 اختبارًا للأسطول على PostgreSQL. واجتاز طلب الدمج رقم 1 تثبيت Linux من أرشيف المصدر مع 150 تحققًا بالمتصفح و10 تحققات لاستعادة قاعدة واحدة. وسجّل طلب الدمج رقم 8 عدد 150 تحققًا بالمتصفح و12 تحققًا لاستعادة قاعدتين محليتين وملفات RustFS ومفاتيح الحماية في Valkey. اختُبرت النسخ السابقة كلٌ على حدة. واستُخدمت محاكاة لأداة Docker في اختبار عقد مشغّل Windows. [أدلة التسليم](../DELIVERY-STATUS.md)

### Earlier core baseline evidence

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

### Earlier preview detail and evidence boundaries / تفاصيل المعاينة السابقة وحدود أدلتها

| Area / المجال | Preview scope / نطاق المعاينة | Recorded evidence / remaining acceptance focus |
|---|---|---|
| Workspace / مساحة العمل | Personal, team and organization modes; configurable approval/driver requirements; currency, time zone and units | Live personal-settings persistence and independent-tenant checks passed; source, browser and suite coverage support the other settings. Validate deployed roles/configuration. |
| Guided setup / التهيئة الموجّهة | Saves operational settings through Fleet's API, with a browser-local progress/checkpoint per tenant/user | Exercised in the earlier installed UI workflow. Workspace provisioning and identity permissions remain in Admin. Setup progress is browser-local. |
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
| CSV / تبادل البيانات | Vehicle server validation, preview, atomic import and scoped export, with reusable source-column mapping | Earlier installed browser acceptance covers mapping and import. UTF-8, 1 MB/500 rows. The current browser retains only column mappings, scoped by tenant and user. |
| QR / رمز المركبة | Shortcut to an authenticated vehicle record | Protected route/source and browser coverage; QR grants no access. Actual printed-label/device scan acceptance is a target-environment step. |
| Web UX / تجربة الويب | Arabic/English, RTL/LTR, light/dark and responsive layouts | Earlier Admin/Dashboard regression and installed-browser results cover their recorded flows. Re-run exact-candidate verification before updating accepted claims. |
| Product site / الصفحة | Static bilingual landing, illustrative tour and setup guide | 24 layout cases plus 320px checks passed, including local assets and interactions. No public site deployment or accessibility certification is implied. |

### Explicitly separate capabilities

| Capability | Status | Public-copy rule |
|---|---|---|
| Ghayl AI sourced search/summaries | Planned optional integration; not connected | Say “planned” or “integration in preparation.” Do not demonstrate synthetic answers as real output. |
| GPS/live map/OBD/CAN telemetry | Not connected; provider/device integration required | Do not say “live tracking,” “automatic diagnostics” or “automatic odometer sync.” |
| Native mobile application | Inherited experimental foundation | Do not claim published iOS/Android applications or store availability. Responsive web and native mobile are different deliverables. |
| Offline inspection synchronization | R3 target | Claim offline support after actual device persistence, conflict and retry checks pass. |
| Automated recurring work orders | Implemented server with current PostgreSQL verification; deployed job/browser acceptance tracked separately | Explain enabled rules, one active occurrence, completion-based advancement and the actual worker dependency. Do not imply autonomous maintenance or guaranteed timing. |
| EV charging sessions and kWh costs | Not implemented | Electric vehicles can use records, tasks and maintenance. Fuel entries are liquid-fuel records and are rejected for electric vehicles. Do not relabel litres as kWh or advertise charging-cost reports. |
| Ownership-cost assumptions | R3 target separate from current recorded costs | Current reporting totals recorded fuel, completed-work-order cost and expenses. Any accepted ownership-cost estimate needs explicit assumptions. |
| Routing/traffic/maps/fuel cards | Separate integrations | Do not imply provider agreements, coverage, subscriptions or live data. |

### Truthful demonstration rules

- The site illustration uses fictional sample data and is labelled in both languages. It is not an application screenshot or live environment.
- Use real application screenshots only from an isolated sample workspace, with no personal/customer data or secrets visible.
- Keep noindex on the private draft. Noindex is not access control; the repository and any preview hosting must remain private.
- Do not add adoption counts, uptime promises, savings percentages, response-time guarantees, certifications or customer logos without a verifiable basis.
- When a release is tested, record the commit, environment, results and limitations in the release evidence. Then update this matrix and the landing-page status together.

### Implementation references

- [Fleet API contract](../../src/Modules/Fleet/API-CONTRACT.md)
- [C# contracts](../../src/Modules/Fleet/Modules.Fleet.Contracts/FleetContracts.cs)
- [Finance/warranty contracts](../../src/Modules/Fleet/Modules.Fleet.Contracts/FleetFinanceContracts.cs)
- [Recurring maintenance contracts](../../src/Modules/Fleet/Modules.Fleet.Contracts/FleetAutomationContracts.cs)
- [Static site guide](../../site/README.md)
- [Release checklist](release-checklist.md)

These references describe the private codebase; they are not public documentation URLs.
