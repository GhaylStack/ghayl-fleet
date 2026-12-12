# Fleet 1.1 · التكاملات | Integrations

[التشغيل الأول · First run](../FIRST-RUN.md) · [API](../../src/Modules/Fleet/API-CONTRACT.md) · [Mobile · الهاتف](../../clients/mobile/README.md) · [Operations · التشغيل](../OPERATIONS.md)

## داخل التطبيق · In the app

- [بطاقات الوقود · Fuel-card CSV](../../src/Modules/Fleet/FUEL-CARD-HTTP.md) — من سجلات الوقود عاين الملف وتحقق من الصفوف ثم راجع المعاملة. المطابقة لا تنشئ مصروفًا. Users with current Manage and owner access can map, validate, import, reconcile, reopen and review decisions. A provider login is unnecessary. Do not enter card numbers or secrets.
- [تقدير مسار مطرح · Mutrah driving estimates](routing.md) — فعّل المكوّن الاختياري لمساحات محددة. OSRM runs locally against the included OpenStreetMap extract. Ordered road distance and time only, without live traffic or navigation.
- [التتبّع والتشخيص · Devices](devices.md) — يربط مسؤول مخوّل الجهاز من سجل المركبة بعد إعداد ملف الموافقة. Approved installations can pull recent Traccar positions and import read-only diagnostic captures. A synthetic source is visibly labeled.
- [ملخص الصيانة · Maintenance brief](#brief) — يظهر في استشراف قاعدة الصيانة الدورية. Requires a local adapter for optional AI selection. The underlying maintenance workflow remains independent.

<a id="brief"></a>
## الصيانة والمصادر · Maintenance and sources

افتح قاعدة صيانة دورية ثم اعرض الاستشراف لمراجعة الرحلات المكتملة وقراءات المسافة وسجلات الصيانة. يستند تقدير موعد بلوغ حد العدّاد إلى معدل المسافة المرصود خلال فترة أقصاها 90 يومًا. لا يغيّر التقدير موعد أمر العمل ولا يثبت عطلًا. تظل جدولة الصيانة وفق التاريخ والعدّاد وساعات المحرك منفصلة.

Open the outlook on a recurring maintenance rule. Review its underlying records, revisions and reasons for missing estimates. The observed distance per elapsed day projects when the odometer threshold might be reached. It has no calibrated failure probability. The date, distance and hour scheduler remains authoritative for work orders.

### Ghayl AI

لتفعيل اختيار القراءات، وفّر مهايئًا موثوقًا على واجهة loopback داخل بيئة شبكة API، ثم عرّف المتغيرات التالية في بيئة خدمة API وأعد إنشاء الخدمة. اتركها غير معيّنة عند عدم توفر المهايئ. لا يرسل التطبيق معلومات الحساب أو المعرّفات أو الملاحظات. لا تستخدم المهايئ مع بيانات تشغيلية دون مراجعة سياسة حفظ الطلبات وموافقة الجهة المالكة.

Configure these environment variables on the API service only if you operate an approved Ghayl AI bridge exposing the compatible chat-completions contract in the API's network namespace. Replace the example model and workspace. No bridge, provider account or model is bundled.

```yaml
services:
  api:
    environment:
      FleetAI__Tenants: workspace-a
      FleetAI__Model: your-local-model
      FleetAI__LoopbackPort: "11434"
```

On an explicit request Fleet posts the model and two messages to `http://127.0.0.1:<port>/v1/chat/completions`. A bounded list contains observation type, date, numeric odometer and index for up to 20 authorized trips or completed service records. The first choice's message content must be a JSON array of one to three distinct indexes, e.g. `[0,2]`. Fleet checks the underlying revisions and user scope again and displays only its own original values with source identifiers. Arbitrary generated text is discarded. Invalid replies, timeout and missing data do not affect manual access. Confirm compatibility and inference quality with your particular bridge. No native Ghayl AI service was available during qualification.

يختار المهايئ حتى ثلاثة فهارس من عشرين قراءة مصرحًا بها. يعيد الخادم التحقق من الصلاحيات وإصدارات السجلات ولا يعرض نصًا حرًا مولّدًا. لم تتوفر خدمة Ghayl AI للتحقق من توافقها الفعلي أو دقة الاختيار.
