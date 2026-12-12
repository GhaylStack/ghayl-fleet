<p align="center">
  <a href="https://ghaylstack.github.io/ghayl-fleet/"><img src="branding/showcase/cover.svg" width="100%" alt="غيل فليت لإدارة المركبات والرحلات والصيانة"></a>
</p>

<p align="center"><strong>تابع المركبة من الحجز الأول حتى آخر أمر صيانة.</strong><br>
استضف غيل فليت على خادمك لإدارة مركباتك ومواعيد السائقين وتكاليف التشغيل بالعربية والإنجليزية، دون اشتراك مدفوع إلزامي.</p>

<p align="center">
  <a href="START-HERE.md#source-zip"><strong>التحقق والبدء</strong></a> ·
  <a href="https://github.com/GhaylStack/ghayl-fleet/releases/download/v1.1.0/ghayl-fleet-v1.1.0.zip"><strong>تنزيل ZIP</strong></a> ·
  <a href="https://ghaylstack.github.io/ghayl-fleet/docs.html"><strong>الدليل</strong></a> ·
  <a href="https://ghaylstack.github.io/ghayl-fleet/">الموقع</a> ·
  <a href="https://github.com/GhaylStack/ghayl-fleet/releases/tag/v1.1.0">v1.1.0</a>
</p>

<p align="center">
  <a href="https://github.com/GhaylStack/ghayl-fleet/actions/workflows/ci.yml"><img alt="فحوص التطبيق" src="https://github.com/GhaylStack/ghayl-fleet/actions/workflows/ci.yml/badge.svg?branch=main"></a>
  <a href="https://github.com/GhaylStack/ghayl-fleet/actions/workflows/install-acceptance.yml"><img alt="التثبيت والاستعادة" src="https://github.com/GhaylStack/ghayl-fleet/actions/workflows/install-acceptance.yml/badge.svg?branch=main"></a>
</p>

<p align="center"><strong>العربية</strong> · <a href="README.md">English</a></p>

# غيل فليت

ابدأ بمركبة واحدة أو نظّم أسطولًا موزعًا على وحدات. اختر نمط الفرد أو الفريق أو المؤسسة واضبط العملة والمنطقة الزمنية وسياسة الموافقة حسب مساحة العمل.

## استكشف غيل فليت

استعرض سجل المركبة ولوحة الأسطول بالعربية على الحاسوب ومتصفح الهاتف. تعرض الصورتان نسخة سابقة متصلة بقاعدة PostgreSQL وبيانات اصطناعية، وتظهر قراءة العداد المحفوظة بعد رحلة طولها 25 كم.

<p align="center">
  <a href="docs/marketing/previews/real-vehicle-ar-desktop.png"><img src="docs/marketing/previews/real-vehicle-ar-desktop.png" width="73%" alt="سجل المركبة بالعربية على الحاسوب من نسخة سابقة ببيانات اصطناعية"></a>
  <a href="docs/marketing/previews/real-overview-ar-mobile.png"><img src="docs/marketing/previews/real-overview-ar-mobile.png" width="23%" alt="لوحة الأسطول بالعربية على متصفح الهاتف من نسخة سابقة"></a>
</p>

### صور إضافية · تقدير المسار بالعربية

اعرض تقدير مسافة القيادة ومدتها عبر تكامل OSRM الاختياري ضمن الطرق المشمولة في مطرح. هذه لقطة فعلية بالعربية من متصفح الهاتف ببيانات رحلة توضيحية.

<p align="center">
  <a href="site/assets/tour/route-ar.png"><img src="site/assets/tour/route-ar.png" width="320" alt="تقدير المسار بالعربية في متصفح الهاتف"></a>
</p>

## ماذا يمكنك إدارته؟

| المهمة | ما يمكنك فعله |
| --- | --- |
| تجهيز المركبات | استورد CSV بعد ربط الأعمدة ومعاينة الأخطاء، وراجع الوثائق والجاهزية وافتح سجل المركبة برمز QR بعد تسجيل الدخول. |
| تنظيم الرحلات | راجع التوفر والتقويم، واعتمد الرحلات وجدولها وعالج التعارضات وسجّل قراءتَي الانطلاق والعودة. |
| متابعة الصيانة | حوّل عيوب الفحص إلى أوامر عمل، وتابع المواعيد والقطع والمخزون والضمانات والإطارات. |
| ضبط التكاليف | سجّل الوقود باللتر والشحن بالكيلوواط ساعة، وطابق معاملات بطاقات الوقود من CSV مع السجلات القائمة. |
| إعداد التقارير | حدّد الفترة ونطاق المركبات ثم صدّر التقرير بصيغة CSV أو XLSX أو PDF وفق الصلاحيات. |

يعمل الويب والخادم مستقلين. يتطلب تقدير مسافة الرحلة ومدتها إعداد OSRM وبيانات طرق للمنطقة. راجع [التكاملات الاختيارية](docs/integrations/README.md) و[حدود الدعم](KNOWN-LIMITATIONS.md) قبل استخدام التتبع أو التشخيص أو تطبيقات الهاتف.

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

## التشغيل المحلي

[تحقق من البصمة وفكّ الحزمة](START-HERE.md#source-zip) في مجلد قصير المسار. تحتاج إلى Docker بحاويات Linux وإضافة Compose v2 واتصال بالإنترنت للبناء الأول. [التشغيل الأول](docs/FIRST-RUN.md) · [ترقية تثبيت قائم](docs/FIRST-RUN.md#upgrade)

**Windows مع Docker Desktop** — من مجلد الإصدار بعد فك الضغط

```powershell
.\run-local.cmd
```

**Linux / WSL2**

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
