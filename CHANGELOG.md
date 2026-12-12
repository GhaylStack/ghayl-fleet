# Ghayl Fleet changelog

## 1.1.0

- Reconcile local fuel-card CSV transactions against existing entries with review history. Compare spending periods and open the contributing records. Follow alerts directly to the affected resource.
- Estimate a trip on optional local OSRM road data. Configure location, read-only diagnostics and driving evidence per vehicle, or connect an optional local maintenance evidence selector.
- Improve mobile trips and inspection retries, keyboard navigation, small screens and bilingual installation guides. See [verification and limits](docs/acceptance/v1.1.0.md).
- طابق معاملات الوقود المحلية وراجع سجل القرارات وقارن تكاليف الفترات وتتبع مصادرها. افتح السجلات من التنبيهات، وقدّر مسافة الرحلة ومدتها مع التوجيه المحلي الاختياري.
- تحسّنت رحلات الهاتف ومزامنة الفحوص والتنقل بلوحة المفاتيح وأدلة التشغيل. راجع حدود التتبع والتشخيص وتحليل القيادة ومصادر الصيانة في [دليل التكاملات](docs/integrations/README.md).

## 1.0.0

- Run the web app and server from a self-hosted Docker Compose installation. Create workspaces and configure policies, time zone, units and currency.
- Manage vehicles, drivers, trip availability and booking conflicts, inspections, maintenance and inventory.
- Import vehicle CSV files, record fuel and EV charging separately, and export filtered Arabic or English reports to CSV, XLSX and PDF.
- See [platform and integration limits](KNOWN-LIMITATIONS.md) for native mobile, field tracking, routing and diagnostics.

### غيل فليت 1.0.0

- شغّل الويب والخادم محليًا باستخدام Docker Compose وأنشئ مساحات العمل واضبط السياسات والمنطقة الزمنية والوحدات والعملة.
- أدر المركبات والسائقين وتوفرهم للرحلات وتعارض الحجوزات والفحوص والصيانة والمخزون.
- استورد المركبات من CSV، وسجّل الوقود والشحن الكهربائي كلًا على حدة، وصدّر التقارير المصفّاة بالعربية أو الإنجليزية بصيغ CSV وXLSX وPDF.
- راجع [حدود دعم المنصات والتكاملات](KNOWN-LIMITATIONS.md) لتطبيقات الجوال والتتبع الميداني والتوجيه والتشخيص.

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
