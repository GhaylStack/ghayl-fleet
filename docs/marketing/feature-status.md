# Feature status / حالة المزايا

**Snapshot: 2026-12-05. Visibility: private.** Local acceptance and hosted code validation are complete for the recorded code candidates. Target deployment, restore drill, SMTP and storage acceptance remain pending. No public release has occurred.

**الحالة:** المستودع خاص مؤقتًا. نجحت اختبارات الخادم والواجهات على GitHub، إضافة إلى قبول محلي متصل بقاعدة بيانات فعلية. يبقى التحقق من بيئة النشر والاستعادة والبريد والتخزين. هذه النتائج لا تعني إتاحة خدمة إنتاجية للعامة.

## Acceptance evidence at this checkpoint

- Complete solution on GitHub: Release build with **0 warnings / 0 errors**, and **2,511 tests passed without failures or skips**. [Backend evidence](../acceptance/hosted-backend.json).
- Fleet suite in the real PostgreSQL test environment: **46 passed, zero skipped** — 16 persistence, 27 rules/localization, 2 model and 1 authorization.
- Real HTTP API: **27 checks passed** with explicit migrations, authentication and synthetic records in disposable PostgreSQL; the [sanitized acceptance result](../acceptance/live-api.json) records the exact run.
- Admin: final hosted full suite **264 passed**; build succeeded and lint has 0 errors / 8 inherited warnings.
- Dashboard: final hosted full suite **403 passed**; build succeeded and lint has 0 errors / 12 inherited warnings. Earlier local failures and targeted corrections remain in the [exact Dashboard record](dashboard-verification.md).
- Actual Dashboard, API and PostgreSQL: **33 checks passed** without intercepted API responses or injected authentication. The real UI persisted a vehicle, completed a 25 km journey, recorded OMR 2.100 fuel cost, and saved Arabic preference. [Actual-browser acceptance](../acceptance/real-dashboard.md).
- Both clients: `npm audit --omit=dev` reports **0 runtime vulnerabilities** at this checkpoint.
- Static product site: **24 passing layout cases plus 320px checks**. [Review and limits](claims-review.md).

[Delivery status](../DELIVERY-STATUS.md) records the code commits and successful job URLs, including verification that the backend source was unchanged by the final Admin catalog correction. It distinguishes completed local/hosted checks from pending operational gates. The browser regression suites use API fixtures; the 33-check actual-browser journey and 27-check HTTP acceptance use the real API and PostgreSQL.

## Implemented scope and evidence boundaries

| Area / المجال | Current release scope / نطاق النسخة | Recorded evidence / remaining acceptance focus |
|---|---|---|
| Workspace / مساحة العمل | Personal, team and organization modes; configurable approval/driver requirements; currency, time zone and units | Live personal-settings persistence and independent-tenant checks passed; source, browser and suite coverage support the other settings. Validate deployed roles/configuration. |
| Vehicles / المركبات | Identity, kind, ownership, readings, technical state, expiry dates and organizational ownership | Live persistence, stale-revision rejection and tenant isolation passed; persistence tests cover scoped access and concurrent edits. |
| Drivers / السائقون | Details, license categories/expiry and active status | Rules/persistence coverage includes eligibility and cross-vehicle driver conflicts; targeted browser checks cover eligible selectors. |
| Trips / المهام | Create, approve when required, schedule, start, complete and cancel | Live schedule/start/complete and concurrent booking exclusion passed; rules/persistence tests cover configurable approval, eligibility and state/revision safeguards. |
| Assignments / التخصيصات | Organizational vehicle assignments and returns | Persistence coverage verifies ownership versus beneficiary access and limits temporary access to the assignment period. |
| Work orders / أوامر العمل | Create/start/complete/cancel; blocking state, costs and readings | Live failed-inspection linkage and unsafe allocation rejection passed; persistence cases cover safety confirmation and multiple blocking orders. |
| Inspections / الفحوص | Checklist results, failure follow-up and linked work orders | Live failed inspection creates a linked work order; rules/persistence cases cover failure notes and safety restrictions. |
| Service plans / خطط الصيانة | Date, odometer or engine-hour due thresholds and completion | Persistence coverage exercises all three threshold types and separates readiness from availability. Automatic recurrence remains outside the claim. |
| Fuel / الوقود | Dated liquid-fuel entries, volume, cost and odometer readings | Persistence cases cover reading order, cost reports, currency restrictions and rejection of electric-vehicle fuel records. Charging kWh is unsupported. |
| Parts / القطع | Parts and receipts, issue, return and adjustment | Real HTTP and persistence concurrency checks reject stock overdraw. Validate deployed permissions and actual operational inputs. |
| Reports / التقارير | Recorded fuel/work-order costs and completed-trip distance | Live journey/distance reconciliation passed; persistence cases cover scoped reports, financial entries and repeated local midnight. No full TCO claim. |
| CSV / تبادل البيانات | Vehicle review/validation before import, row errors and scoped export | Live invalid preview/no partial records and scoped export passed; suite coverage includes import batch validation and formula escaping. |
| QR / رمز المركبة | Shortcut to an authenticated vehicle record | Protected route/source and browser coverage; QR grants no access. Actual printed-label/device scan acceptance is a target-environment step. |
| Web UX / تجربة الويب | Arabic/English, RTL/LTR, light/dark and responsive layouts | Admin and Dashboard results are recorded above, with fixture and rerun boundaries. Repeat relevant client journeys against the target deployment. |
| Product site / الصفحة | Static bilingual landing, illustrative tour and setup guide | 24 layout cases plus 320px checks passed, including local assets and interactions. No public site deployment or accessibility certification is implied. |

## Explicitly separate capabilities

| Capability | Status | Public-copy rule |
|---|---|---|
| Ghayl AI sourced search/summaries | Planned optional integration; not connected | Say “planned” or “integration in preparation.” Do not demonstrate synthetic answers as real output. |
| GPS/live map/OBD/CAN telemetry | Not connected; provider/device integration required | Do not say “live tracking,” “automatic diagnostics” or “automatic odometer sync.” |
| Native mobile application | Inherited experimental foundation | Do not claim published iOS/Android applications or store availability. Responsive web and native mobile are different deliverables. |
| Offline inspection synchronization | Future idea | Do not claim offline support until actual persistence/conflict/retry tests pass. |
| Automated recurring work orders | Future extension unless separately verified | Due thresholds and marking a plan complete do not prove automatic recurrence. |
| EV charging sessions and kWh costs | Not implemented | Electric vehicles can use records, tasks and maintenance. Fuel entries are liquid-fuel records and are rejected for electric vehicles. Do not relabel litres as kWh or advertise charging-cost reports. |
| Full TCO/accounting | Outside initial scope | Recorded fuel and work-order costs are not complete ownership costs, depreciation or accounting. |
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
- [Static site guide](../../site/README.md)
- [Release checklist](release-checklist.md)

These references describe the private codebase; they are not public documentation URLs.
