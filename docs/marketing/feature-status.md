# Feature status / حالة المزايا

**Snapshot: 2026-12-05. Visibility: private.** This document records release scope and claim boundaries. It is not a substitute for build, integration or acceptance-test results.

**الحالة:** المستودع خاص مؤقتًا، والتجهيز للإطلاق مستمر. وجود واجهة أو عقد API لا يعني اجتياز التحقق مع الخادم أو جاهزية التشغيل الإنتاجي.

## Scope to validate

| Area / المجال | Current release scope / نطاق النسخة | Required evidence before “released” |
|---|---|---|
| Workspace / مساحة العمل | Personal, team and organization modes; configurable approval and driver requirements; currency, time zone and unit preferences | Authorized settings save/reload, tenant isolation, permissions and correct unit conversion/labels |
| Vehicles / المركبات | Vehicle identity, kind, ownership, readings, technical state, expiry dates, organizational ownership | Validation, unique identifiers, scoped access, revision handling and persistence |
| Drivers / السائقون | Driver details, license categories/expiry and active status | Scope and permission checks, expired/ineligible driver behavior |
| Trips / المهام | Create, approve when required, schedule, start, complete and cancel | State transitions, revision conflicts, booking conflicts, readings, authorization and clear error messages |
| Assignments / التخصيصات | Organizational vehicle assignments and returns | Ownership versus beneficiary distinction, validity dates and access scope |
| Work orders / أوامر العمل | Create/start/complete/cancel; blocking status, estimated/actual costs, readings | Blocking allocation, completion behavior, concurrent edits and linked records |
| Inspections / الفحوص | Vehicle checklist results, failure follow-up and related work orders | Failed-item persistence, safety restriction behavior, traceability and permissions |
| Service plans / خطط الصيانة | Date, odometer or engine-hour due thresholds, completion | Due/overdue edge cases and consistent units; automatic recurrence is not a current claim |
| Fuel / الوقود | Dated fuel entries, volume, cost and odometer readings | Monotonic/valid readings, currency/units, scoped totals and clear electric-vehicle boundaries |
| Parts / القطع | Parts and stock movements including receipts, issue, return and adjustment | Stock balance, permission checks, reason and work-order link, concurrent mutations |
| Reports / التقارير | Recorded costs and completed-trip distance in a date range | Totals reconciled with source rows, dates/time zones, empty-data behavior and no cross-currency assumptions |
| CSV / تبادل البيانات | Vehicle review/validation before import, row errors and scoped export | Duplicate/error cases, no unintended partial import, formula escaping and round-trip sample |
| QR / رمز المركبة | Shortcut to an authenticated vehicle record | Scan/deep-link behavior and access checks; QR does not grant record access |
| Web UX / تجربة الويب | Arabic/English, RTL/LTR, light/dark and responsive layouts | Real server flow, keyboard/focus, small screens, long text, loading/errors and accessible contrast |
| Product site / الصفحة | Static bilingual landing, local assets, illustrative tour, setup guide | Translation completeness, links/assets, theme, tabs, mobile navigation, reduced motion and deployment access |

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
