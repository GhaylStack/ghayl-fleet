# غيل فليت

[English](README.md) · [الموقع](https://ghaylstack.github.io/ghayl-fleet/) · [الإصدار v1.0.0](https://github.com/GhaylStack/ghayl-fleet/releases/tag/v1.0.0) · [تنزيل ZIP](https://github.com/GhaylStack/ghayl-fleet/releases/download/v1.0.0/ghayl-fleet-v1.0.0.zip) · [دليل البداية](docs/FIRST-RUN.md)

أدر المركبات والسائقين والرحلات والصيانة من مساحة عمل تستضيفها بنفسك، بالعربية أو الإنجليزية. يعمل الويب والخادم دون اشتراك مدفوع.

- راجع التقويم وتوفر المركبات والسائقين قبل تأكيد الحجز.
- نظّم الفحوص والصيانة الدورية وأوامر العمل وقطع الغيار.
- سجّل الوقود باللتر والشحن الكهربائي بالكيلوواط ساعة، وتتبّع تكلفة كل منهما على حدة.
- عاين بيانات المركبات المستوردة من CSV وصدّر التقارير المصفّاة بصيغ CSV وXLSX وPDF حسب الصلاحيات.

يشمل الإصدار المستقر تطبيق الويب والخادم. يوضح [نطاق الدعم](KNOWN-LIMITATIONS.md) حالة تطبيقات الجوال والتتبع والتوجيه وOBD-II.

## التشغيل المحلي

[تحقّق من بصمة الحزمة وفكّها](START-HERE.md#source-zip). استخدم Docker مع حاويات Linux وCompose v2 واتصال بالإنترنت للبناء الأول. شغّل الأوامر التالية من جذر الحزمة على Linux أو WSL2.

```sh
cd deploy/docker
sh setup.sh --non-interactive
docker compose up -d --build
docker compose ps -a
```

انتظر انتهاء `migrator` و`rustfs-init` بالرمز `0`، ثم افحص [جاهزية الخادم](http://localhost:8080/health/ready).

1. افتح [لوحة الإدارة](http://localhost:8081) وسجّل الدخول إلى `root` بالبريد `admin@root.com`. اقرأ كلمة المرور `SEED_ADMIN_PASSWORD` محليًا من ملف `deploy/docker/.env` وغيّرها بعد الدخول.
2. أنشئ مساحة عمل بحساب مسؤول خاص بها وانتظر اكتمال التهيئة.
3. افتح [لوحة التشغيل](http://localhost:8082) وسجّل الدخول بمعرّف مساحة العمل وحساب مسؤولها. اضبط المنطقة الزمنية والعملة والوحدات قبل إضافة المركبات.

أبقِ ملف `.env` سريًا وعناوين التشغيل المحلية محصورة في جهازك. راجع [دليل التشغيل والنسخ الاحتياطي](docs/OPERATIONS.md) قبل إتاحة النظام عبر الشبكة.

## البنية

```mermaid
flowchart LR
    admin["لوحة الإدارة"] --> api["واجهة ASP.NET Core API بعد المصادقة"]
    dashboard["لوحة تشغيل الأسطول"] --> api
    api --> fleet["وحدة الأسطول · عمليات ضمن نطاق الصلاحية"]
    fleet --> postgres["PostgreSQL · دليل مساحات العمل وبياناتها"]
    api --> storage["RustFS · الملفات"]
    api --> valkey["Valkey · مفاتيح حماية البيانات"]
```

## بيئة التطوير

ثبّت SDK المحدد في `global.json` ونسخة Node.js الملائمة لملفات الواجهات، ووفّر PostgreSQL. ينسق Aspire الخدمات المحلية عند توفر Docker.

```sh
npm ci --prefix clients/admin
npm ci --prefix clients/dashboard
dotnet build src/GhaylFleet.slnx -c Release
dotnet run --project src/Host/GhaylFleet.AppHost --launch-profile https
```

حسابات وبيانات العرض مخصصة لبيئة تطوير معزولة. تُضبط أسرار الإنتاج وعناوين الخدمات من إعدادات النشر.

يغطّي دليل العمليات الترحيلات والنشر والنسخ الاحتياطي والاستعادة والترقية. ويشرح دليل المستخدم إجراءات العمل اليومية، ويحدّد عقد API واجهات التكامل. [دليل العمليات](docs/OPERATIONS.md) · [دليل المستخدم](docs/OPERATOR-GUIDE.md) · [عقد API](src/Modules/Fleet/API-CONTRACT.md) · [دليل التطوير](DEVELOPMENT.md)

## بنية المستودع

| المسار | المحتوى |
| --- | --- |
| `src/Modules/Fleet` | قواعد الأسطول وتخزين البيانات وواجهة API |
| `clients/dashboard` | لوحة التشغيل |
| `clients/admin` | إدارة مساحات العمل والهوية والمنصة |
| `clients/mobile` | مصدر تطبيق الجوال وفحوص التطوير |
| `site` | موقع المنتج باللغتين |
| `docs` | أدلة المنتج والعمليات وأدلة القبول |

## التراخيص

بُني غيل فليت على غيل ستاك. يضم المصدر الترخيص الأصلي وإشعارات المكونات. يوضح دليل الأمن طريقة الإبلاغ الخاص، ويعرض سجل التغييرات تاريخ الإصدارات. [الترخيص](LICENSE) · [الإشعار](NOTICE) · [إشعارات الأطراف الثالثة](THIRD-PARTY-NOTICES.md) · [مصدر المشروع](UPSTREAM.md) · [الأمن](SECURITY.md) · [سجل التغييرات](CHANGELOG.md)
