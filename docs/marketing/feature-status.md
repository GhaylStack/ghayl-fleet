# Feature status / حالة المزايا

**Private preview · 0.1.0-preview.** The first table describes the web preview source and the scope still being validated for R3. The planned v1.0.0 target requires acceptance on a combined source revision. Earlier test and installed-system evidence is retained below with its original scope. [Delivery evidence](../DELIVERY-STATUS.md)

**معاينة خاصة · 0.1.0-preview.** يصف الجدول الأول وظائف مصدر معاينة الويب والنطاق الذي ما زال قيد التحقق في R3. يتطلب الإصدار المستهدف v1.0.0 قبول نسخة مصدر مجمّعة. تُحفظ أدلة الاختبارات والتثبيت السابقة أدناه بحسب نطاقها الفعلي. [أدلة التسليم](../DELIVERY-STATUS.md)

## Preview and R3 targets / المعاينة وأهداف R3

| Area / المجال | Preview scope / نطاق المعاينة | R3 work and acceptance / العمل والقبول في R3 |
|---|---|---|
| Core web operations / تشغيل الويب الأساسي | Vehicle and driver records, ownership and temporary assignments, trips, maintenance readiness and authenticated QR shortcuts. / سجلات المركبات والسائقين والملكية والتخصيص المؤقت والرحلات والجاهزية الفنية وروابط QR المحمية بالمصادقة. | Exact-candidate API, browser and deployment checks. / تحقق من واجهة API والمتصفح والنشر على النسخة المجمّعة نفسها. |
| Workspace and reporting / مساحة العمل والتقارير | Individual, team and organization profiles, guided setup, mapped vehicle CSV preview/import, scoped exports, Arabic/English, light/dark and recorded costs. / أنماط الفرد والفريق والمؤسسة، والإعداد الموجّه، ومعاينة واستيراد CSV للمركبات بعد ربط الأعمدة، وتصدير بحسب الصلاحيات، وعربية وإنجليزية، ووضعان فاتح وداكن، وتكاليف مسجّلة. | Integrated navigation, accessible views, consistent reporting with filters and matching export, and exact-revision performance evidence. / تنقّل متّسق وواجهات ميسّرة وتقارير تراعي المرشحات وتتطابق مع نتائج التصدير، وقياسات أداء للنسخة المحدّدة. |
| Maintenance, parts and costs / الصيانة والقطع والتكاليف | Inspections, work orders, recurring maintenance by date/km/hour, stock movements, warranties, expenses and recorded costs. / الفحوص وأوامر العمل والصيانة المتكررة بحسب التاريخ أو المسافة أو الساعات، وحركات المخزون والضمانات والمصروفات والتكاليف المسجّلة. | Revisioned templates, tire and serialized-part histories, purchase and partial receipt, with assumptions shown separately from actual cost. / قوالب ذات إصدارات، وسجل للإطارات والقطع المتسلسلة، والشراء والاستلام الجزئي، وعرض افتراضات التكلفة بمعزل عن التكلفة الفعلية. |
| Fuel cards / بطاقات الوقود | Manual liquid-fuel entry. Internal evidence-import work is present in the R3 draft source. / تسجيل الوقود السائل يدويًا. يتضمن مصدر مسودة R3 أعمالًا داخلية لاستيراد أدلة العمليات. | Import and human-reviewed reconciliation await privacy, authorization, persistence and UI acceptance before exposure. / ينتظر الاستيراد والتسوية بعد المراجعة البشرية قبول ضوابط الخصوصية والصلاحيات والتخزين والواجهة قبل إتاحتهما. |
| EV charging / شحن المركبات الكهربائية | Electric vehicle records, trips and maintenance. / سجلات المركبات الكهربائية ورحلاتها وصيانتها. | Separate kWh charging records, energy and cost reporting, and mixed-fleet checks. / سجلات شحن مستقلة بالكيلوواط ساعة وتقارير للطاقة والتكلفة واختبارات للأسطول المختلط. |
| Native and offline inspections / الجوال والفحوص دون اتصال | Responsive web plus the inherited experimental native foundation. / واجهة ويب متجاوبة وأساس تجريبي موروث لتطبيق الجوال. | Encrypted drafts, retries, conflict handling and authorization on sync require signed or development builds tested on actual devices. / تتطلب المسودات المشفّرة وإعادة المحاولة ومعالجة التعارض والتحقق من الصلاحيات عند المزامنة اختبار نسخ تطوير أو نسخ موقّعة على أجهزة فعلية. |
| Telemetry, diagnostics and analytics / القياسات عن بُعد والتشخيص والتحليلات | Operator-entered vehicle records. / سجلات مركبات يُدخلها المشغّل. | Optional authorized GPS and read-only diagnostic adapters, with explainable driver metrics from real events, require provider, hardware and location privacy evidence. / تتطلب محوّلات GPS المصرح بها والتشخيص للقراءة فقط ومقاييس السائقين القابلة للتفسير من أحداث فعلية أدلة تخص المزوّد والأجهزة وخصوصية الموقع. |
| Routing and maps / المسارات والخرائط | Existing trip planning uses entered records. / تستخدم جدولة الرحلات الحالية السجلات المدخلة. | Optional self-hosted route estimates and maps require verified engine and data rights, visible attribution and an accessible fallback. / تتطلب تقديرات المسارات والخرائط الاختيارية ذاتية الاستضافة التحقق من المحرك وحقوق البيانات، وإظهار نسب الحقوق وتوفير بديل ميسّر. |
| Ghayl AI / غيل للذكاء الاصطناعي | Core operations run independently. / تعمل العمليات الأساسية بصورة مستقلة. | Optional read-only assistance requires source citations, scope and revocation checks. Human reviewers remain responsible for decisions. / تتطلب المساعدة الاختيارية للقراءة فقط إحالات إلى المصادر واختبار نطاق الصلاحيات وسحبها. تبقى القرارات مسؤولية المراجعين. |

## Historical extension evidence / أدلة التوسعة السابقة

- Fleet/contracts/migrations/tests builds retained compiler/analyzer checks and completed with **0 warnings / 0 errors**.
- The combined Fleet suite recorded **75/75** against explicit migrations in disposable PostgreSQL. This includes **13 finance facts**, recurring-rule cases, and the model/snapshot check for **16 tenant-aware entities**. [Competitive backend evidence](../acceptance/competitive-backend.json)
- Finance coverage includes real persistence, amount/currency/date validation, owner versus temporary access, tenant/unit visibility before pagination, revision races, correct cost components, null distance ratios, repeated local midnight, live warranty bounds and composite foreign keys.
- PR #1 recorded a Linux Production source-ZIP installation, **150 real-browser checks** and **10 isolated recovery checks** for one database. PR #8 recorded **150 real-browser checks** and **12 isolated recovery checks** covering two local databases, RustFS and Valkey/Data Protection. In the PR #8 run, the second database held a synthetic recovery marker. Each result is scoped to its recorded revision. [PR #1 receipt](../acceptance/installed-zip-20261205.json) · [PR #8 receipt](../acceptance/installed-multidb-20261206.json)
- The later passing hosted source run recorded **2,540 backend tests** (including the 75 Fleet tests), **418 Dashboard browser tests** and **264 Admin browser tests** on `4d818b4eb904165778705aeeb3e0c13baeca31b0`. The separate Windows launcher contract used a simulated Docker CLI. [Delivery evidence](../DELIVERY-STATUS.md)

سجّلت الاختبارات السابقة 75 اختبارًا للأسطول على PostgreSQL. واجتاز طلب الدمج رقم 1 تثبيت Linux من أرشيف المصدر مع 150 تحققًا بالمتصفح و10 تحققات لاستعادة قاعدة واحدة. وسجّل طلب الدمج رقم 8 عدد 150 تحققًا بالمتصفح و12 تحققًا لاستعادة قاعدتين محليتين وملفات RustFS ومفاتيح الحماية في Valkey. اختُبرت النسخ السابقة كلٌ على حدة. واستُخدمت محاكاة لأداة Docker في اختبار عقد مشغّل Windows. [أدلة التسليم](../DELIVERY-STATUS.md)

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

## Earlier preview detail and evidence boundaries / تفاصيل المعاينة السابقة وحدود أدلتها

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

## Explicitly separate capabilities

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
