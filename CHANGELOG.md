# Ghayl Fleet changelog

## R3 integration — in progress / دمج R3 — قيد العمل

- Updated the bilingual repository entry points, clarified preview and target scope, and documented private source ZIP preparation and SHA-256 verification.
- The combined candidate’s accepted feature list and revision will be recorded once its checks are complete. Earlier test and install receipts are linked to their original revisions. [Feature status](docs/marketing/feature-status.md) · [Delivery evidence](docs/DELIVERY-STATUS.md)

- حُدّثت صفحات المستودع بالعربية والإنجليزية، ووُضّح نطاق المعاينة والأهداف، ووُثّقت طريقة إعداد أرشيف المصدر الخاص والتحقق من بصمة SHA-256.
- تُسجّل الوظائف المقبولة ومعرّف النسخة المجمّعة بعد اكتمال الاختبارات. تظل نتائج الاختبارات والتثبيت السابقة مرتبطة بالنسخ التي اختُبرت فعليًا. [حالة المزايا](docs/marketing/feature-status.md) · [أدلة التسليم](docs/DELIVERY-STATUS.md)

- Add recorded EV charging sessions, append-only amendments and separate energy/cost reporting for charging and liquid fuel.
- Add versioned service templates, purchase orders with partial receipts/reversals and an owner-scoped inventory view. Preserve the original stock and expense ledgers as the cost source.
- Add a mobile inspection outbox with SQLCipher, biometric key access and a server-side submission receipt. Android and iOS device qualification is pending.
- Match vehicle list and CSV filters, save named filters per workspace and account, and show maintenance estimates only when dated evidence supports them.
- Register serialized tires and record revision-protected installations, moves, swaps and removals with stock or external provenance and an optional work-order link.
- Add current device-approval checks and bounded diagnostic and driver evidence. Local Traccar and OSRM checks used synthetic scenarios. Provider activation and hardware acceptance remain pending.
- Separate the bilingual public site staging from private source archives and optional reviewed installers. Track coordinated recovery against the final PostgreSQL TCP listener.

- أُضيف تسجيل جلسات الشحن الكهربائي وتصحيحها بسجل محفوظ، مع فصل الطاقة والتكلفة عن الوقود السائل.
- أُضيفت إصدارات قوالب الصيانة وأوامر الشراء والاستلام الجزئي والعكس، وعرض مخزون مقيّد بالوحدة المالكة. تبقى سجلات المخزون والمصروفات الحالية مرجع التكلفة.
- أُضيفت قائمة فحوص معلّقة مشفّرة عبر SQLCipher ومفتاح بيومتري وإيصال إرسال في الخادم. لا يزال التحقق على أجهزة Android وiOS مطلوبًا.
- تتطابق مرشحات قائمة المركبات مع CSV، ويمكن حفظها باسم لكل مساحة وحساب. تُعرض تقديرات الصيانة عند توفر أدلة مؤرخة كافية.
- أُضيف سجل تسلسلي للإطارات مع تركيبها ونقلها وتبديلها وفكها بتتبّع المراجعة. يمكن ربط مصدر الإطار بالمخزون أو بمرجع خارجي وربط عملية التركيب بأمر العمل.
- أُضيف التحقق من موافقة الجهاز الحالية وسجلات تشخيص وتحليل سائق محدودة النطاق. استُخدمت رحلات اصطناعية في اختبارات Traccar وOSRM المحلية. يبقى تفعيل المزوّد وقبول الأجهزة مطلوبين.
- فُصل تجهيز الموقع العام الثنائي عن أرشيف المصدر الخاص وروابط التثبيت الاختيارية الخاضعة للمراجعة. يعتمد فحص الاستعادة على مستمع TCP النهائي في PostgreSQL.
## 0.1.0-preview — private acceptance, unreleased

- Establish an independent application from GhaylStack v1.0.1. Exact provenance is recorded in UPSTREAM.md.
- Add a dedicated Fleet module and Arabic/English operational workspace for vehicles, people, journeys, maintenance, inspections, fuel, parts, assignments and service reminders.
- Add personal, team and organization profiles, configurable operating policies, currency, time zone and display units.
- Separate ownership, temporary assignment, technical condition and scheduling; enforce permissions and tenant boundaries on the server.
- Prepare a bilingual product site, competitor research, operator guidance and deployment acceptance evidence.
- Add local Docker setup for POSIX shells and Windows PowerShell, generated independent credentials, loopback network defaults, and repeat-safe configuration handling.
- Add acceptance from a clean GitHub source ZIP against Production Compose, with evidence retained separately from private runtime data.
- Add recurring preventive maintenance by date, odometer and engine hours, a five-minute background scheduler, duplicate-safe work-order generation, pause/resume and cycle advancement after measured completion.
- Add revision-protected vehicle expenses, vehicle/component warranties, expiry warnings and recorded-cost summaries that combine fuel, completed maintenance and additional expenses without counting stock issues twice.
- Add guided workspace setup and CSV header mapping, preview and reusable browser mappings scoped to the signed-in user and workspace.
- Extend installed-system verification to actual UI workflows, object access, SMTP and coordinated database/object/key-ring restoration into isolated fresh volumes.

This milestone was verified privately. The delivery record keeps Fleet’s checked revisions and results, and the upstream file records the GhaylStack foundation. [Delivery evidence](docs/DELIVERY-STATUS.md) · [Upstream](UPSTREAM.md)
