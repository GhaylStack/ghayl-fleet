<p align="center">
  <a href="https://ghaylstack.github.io/ghayl-fleet/"><img src="branding/showcase/cover-ar.svg" width="100%" alt="غيل فليت لإدارة المركبات والرحلات والصيانة"></a>
</p>

<p align="center" dir="rtl"><strong>تابع مركبتك من الحجز حتى الصيانة.</strong><br>
غيل فليت تطبيق مفتوح المصدر مبني على ‎.NET 11 لإدارة المركبات ومواعيد السائقين وتكاليف التشغيل على خادمك. تدعم واجهات الويب العربية والإنجليزية والكتابة من اليمين إلى اليسار.</p>

<p align="center" dir="rtl">
  <a href="https://ghaylstack.github.io/fleet-demo/?lang=ar"><strong>جرّب حجز رحلة ←</strong></a> ·
  <a href="https://github.com/GhaylStack/ghayl-fleet/releases/download/v1.1.0/ghayl-fleet-v1.1.0.zip"><strong>تنزيل المصدر <bdi>ZIP · v1.1.0</bdi></strong></a> ·
  <a href="#run-locally"><strong>شغّل محليًا ←</strong></a>
</p>

<p align="center" dir="rtl">
  <a href="https://ghaylstack.github.io/easy/?app=fleet&amp;lang=ar#install">خيارات التثبيت</a> ·
  <a href="https://ghaylstack.github.io/ghayl-fleet/#tour">جولة في المنتج</a> ·
  <a href="https://ghaylstack.github.io/ghayl-fleet/docs/ar/">دليل فليت</a> ·
  <a href="START-HERE.md#source-zip">تحقّق من الحزمة</a>
</p>

<p align="center">
  <a href="https://github.com/GhaylStack/ghayl-fleet/actions/workflows/ci.yml"><img alt="فحوص التطبيق" src="https://github.com/GhaylStack/ghayl-fleet/actions/workflows/ci.yml/badge.svg?branch=main"></a>
  <a href="https://github.com/GhaylStack/ghayl-fleet/actions/workflows/install-acceptance.yml"><img alt="التثبيت والاستعادة" src="https://github.com/GhaylStack/ghayl-fleet/actions/workflows/install-acceptance.yml/badge.svg?branch=main"></a>
</p>

<p align="center"><strong>العربية</strong> · <a href="README.md">English</a> · <a href="https://github.com/GhaylStack/ghayl-fleet/releases/tag/v1.1.0">الإصدار 1.1.0</a></p>

<div dir="rtl" lang="ar">

## استكشف غيل فليت

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="branding/showcase/fleet-overview-ar-dark.png">
  <img src="branding/showcase/fleet-overview-ar.png" width="100%" alt="لوحة أسطول تجريبي تعرض 24 مركبة و6 رحلات جارية وتنبيهات الصيانة">
</picture>

من شاشة واحدة، راجع المركبات المتاحة والرحلات الجارية وأوامر الصيانة المفتوحة. تعرض اللقطة واجهة التطبيق ببيانات تجريبية محاكية.

<p align="center"><a href="branding/showcase/fleet-overview-ar.png">المظهر الفاتح</a> · <a href="branding/showcase/fleet-overview-ar-dark.png">المظهر الداكن</a> · <a href="site/assets/tour/route-ar.png">تقدير مسار الرحلة</a> · <a href="docs/marketing/previews/real-vehicle-ar-desktop.png">سجل المركبة</a> · <a href="docs/marketing/previews/real-overview-ar-mobile.png">عرض الهاتف</a></p>

تعرض صورتا سجل المركبة والهاتف نسخة ويب سابقة. يستخدم [تقدير المسار الاختياري](https://ghaylstack.github.io/ghayl-fleet/docs/ar/routing/) بيانات خرائط محلية لجزء من مطرح في سلطنة عُمان.

### جرّب غيل فليت في المتصفح

[احجز مركبة تجريبية](https://ghaylstack.github.io/fleet-demo/?lang=ar)، ثم غيّر قراءة العدّاد عند إعادتها وقارن المسافة الفعلية بالتقدير. في [مثال تكاليف الأسطول](https://ghaylstack.github.io/ghayl-fleet/#fleet-example)، استبعد المركبة المتوقفة. تنخفض تكلفة الكيلومتر من 0.167 إلى 0.117 ريال عُماني لأنك استبعدت فاتورة الصيانة وبقيت المسافة ثابتة.

## ماذا يمكنك إدارته؟

ابدأ بمركبة واحدة أو وزّع أسطولك على فرق العمل. اختر [مساحة عمل](https://ghaylstack.github.io/ghayl-fleet/docs/ar/workspace/) لفرد أو فريق أو مؤسسة، وحدّد متى تتطلب الرحلة موافقة أو تعيين سائق.

| المهمة | ما يمكنك فعله |
| --- | --- |
| [المركبات](https://ghaylstack.github.io/ghayl-fleet/docs/ar/vehicles/) | عاين البيانات قبل [استيراد ملف CSV](https://ghaylstack.github.io/ghayl-fleet/docs/ar/import/)، وراجع الوثائق والجاهزية، وافتح سجل المركبة برمز QR بعد تسجيل الدخول. |
| [الرحلات والحجوزات](https://ghaylstack.github.io/ghayl-fleet/docs/ar/trips/) | تحقّق من توفّر المركبة والسائق، وعالج تعارض المواعيد، وسجّل [الإسناد المؤقت](https://ghaylstack.github.io/ghayl-fleet/docs/ar/assignments/) مع بقاء الملكية للجهة الأصلية. |
| [الفحص](https://ghaylstack.github.io/ghayl-fleet/docs/ar/inspections/) | حوّل عيوب الفحص إلى أوامر عمل، وجدوِل [الصيانة الدورية](https://ghaylstack.github.io/ghayl-fleet/docs/ar/maintenance/) حسب التاريخ أو المسافة أو ساعات تشغيل المحرك. |
| [القطع والمشتريات](https://ghaylstack.github.io/ghayl-fleet/docs/ar/parts/) | استلم المخزون واصرف القطع لأمر العمل، وتابع كل إطار في [سجل الإطارات](https://ghaylstack.github.io/ghayl-fleet/docs/ar/tires/) وراجع [الضمانات](https://ghaylstack.github.io/ghayl-fleet/docs/ar/warranties/). |
| [الوقود والشحن](https://ghaylstack.github.io/ghayl-fleet/docs/ar/charging/) | سجّل الوقود باللتر والشحن بالكيلوواط ساعة، وطابق معاملات [بطاقات الوقود](https://ghaylstack.github.io/ghayl-fleet/docs/ar/fuel-cards/) مع السجلات القائمة لتجنّب احتساب التكلفة مرتين. |
| [التقارير](https://ghaylstack.github.io/ghayl-fleet/docs/ar/reports/) | راجع تكاليف الإصلاح والوقود والشحن و[المصروفات الأخرى](https://ghaylstack.github.io/ghayl-fleet/docs/ar/expenses/)، ثم صدّر تقرير الفترة بصيغة CSV أو XLSX أو PDF حسب صلاحياتك. |

### من الحجز إلى تكلفة الكيلومتر

احجز المركبة وسجّل قراءة العدّاد عند الانطلاق **1000 كم** وعند العودة **1025 كم**. عند إتمام الرحلة تُضاف **25 كم** إلى مسافة الرحلات في التقرير. يحسب فليت تكلفة الكيلومتر بقسمة التكاليف المسجّلة على مجموع مسافات الرحلات المكتملة خلال الفترة المحددة.

![طلب الرحلة واعتمادها عند الحاجة ثم جدولتها وتسجيل قراءتَي العدّاد وإضافة المسافة إلى التقرير](branding/showcase/request-ar.svg)

## بنية النظام

![تتصل لوحتا الإدارة والتشغيل وتطبيق الجوال المبني باستخدام Expo بخادم فليت الذي يستخدم PostgreSQL وValkey وRustFS](branding/showcase/architecture-ar.svg)

أدر مساحات العمل والحسابات من لوحة الإدارة، وتابع المهام اليومية في لوحة التشغيل. يتحقّق [خادم فليت](https://ghaylstack.github.io/ghayl-fleet/docs/ar/architecture/) من مساحة العمل وصلاحيات المستخدم ونطاقه التنظيمي قبل حفظ الحجز. تحفظ PostgreSQL السجلات، ويُستخدم Valkey للتخزين المؤقت ومفاتيح الحماية، ويخزّن RustFS الملفات المرفوعة.

<a id="run-locally"></a>

## ابدأ التشغيل · الإصدار 1.1.0

[تحقّق من بصمة الأرشيف](START-HERE.md#source-zip) وفكّه في مجلد قصير المسار يمكنك الكتابة فيه. تحتاج إلى Docker بحاويات Linux وإضافة Compose v2 واتصال بالإنترنت للبناء الأول. إذا كانت لديك بيانات سابقة، فاتبع [خطوات الترقية](https://ghaylstack.github.io/ghayl-fleet/docs/ar/upgrade/) قبل تشغيل الإعداد.

**Windows مع Docker Desktop** · نفّذ الأمر من مجلد الإصدار بعد فك الضغط.

<div dir="ltr">

```powershell
.\run-local.cmd
```

</div>

**Linux أو WSL2** · ابدأ من مجلد الإصدار على نظام ملفات Linux.

<div dir="ltr">

```sh
cd deploy/docker
sh setup.sh --non-interactive
docker compose up -d --build
docker compose ps -a
```

</div>

انتظر انتهاء `migrator` و`rustfs-init` بالرمز `0`، ثم افحص [جاهزية الخادم](http://localhost:8080/health/ready).

1. افتح [لوحة الإدارة](http://localhost:8081) وسجّل الدخول إلى `root` بالبريد `admin@root.com`. اقرأ كلمة المرور `SEED_ADMIN_PASSWORD` محليًا من ملف `deploy/docker/.env` وغيّرها بعد الدخول.
2. أنشئ مساحة عمل بحساب مسؤول خاص بها وانتظر اكتمال التهيئة.
3. افتح [لوحة التشغيل](http://localhost:8082) وسجّل الدخول بمعرّف مساحة العمل وحساب مسؤولها. اضبط المنطقة الزمنية والعملة والوحدات قبل إضافة المركبات.

أبقِ ملف `.env` سريًا وعناوين التشغيل المحلية محصورة في جهازك. راجع [دليل النشر](https://ghaylstack.github.io/ghayl-fleet/docs/ar/deployment/) و[النسخ الاحتياطي والاستعادة](https://ghaylstack.github.io/ghayl-fleet/docs/ar/backup/) قبل إتاحة النظام عبر الشبكة.

<details>
<summary>التطوير باستخدام Aspire واستكشاف ملفات المشروع</summary>

ثبّت [إصدار SDK المحدد للمشروع](global.json) وإصدار Node.js المتوافق مع واجهتَي الويب، إلى جانب npm وDocker. نفّذ الأوامر من المجلد الرئيسي للمشروع.

<div dir="ltr">

```sh
npm ci --prefix clients/admin
npm ci --prefix clients/dashboard
dotnet build src/GhaylFleet.slnx -c Release
dotnet run --project src/Host/GhaylFleet.AppHost --launch-profile https
```

</div>

افتح العناوين التي يعرضها [Aspire](https://ghaylstack.github.io/ghayl-fleet/docs/ar/development/). استخدم حسابات التطوير في بيئة معزولة.

| المسار | المحتوى |
| --- | --- |
| `src/Modules/Fleet` | قواعد الأسطول وتخزين البيانات وواجهة API |
| `clients/dashboard` | لوحة التشغيل |
| `clients/admin` | إدارة مساحات العمل والهوية والمنصة |
| `clients/mobile` | مصدر تطبيق الجوال وفحوص التطوير |
| `site` | موقع المنتج باللغتين |
| `docs` | أدلة المنتج والعمليات وأدلة القبول |

</details>

**ميزات في نسخة التطوير خارج الإصدار 1.1.0** · [سطر الأوامر](docs/CLI.md) · [مراجعة التكاليف بلا مسافة](docs/COST-REVIEW.md#ar)

## جودة الإصدار والتحقّق

يغطّي [سجل قبول الإصدار 1.1.0](docs/acceptance/v1.1.0.md) تطبيق الويب والخادم. تعرض [GitHub Actions](https://github.com/GhaylStack/ghayl-fleet/actions) نتائج الفحوص الحالية، ومنها التثبيت والاستعادة. يتوفر [مصدر تطبيق الجوال](https://ghaylstack.github.io/ghayl-fleet/docs/ar/mobile/) للتطوير باستخدام Expo. ما زال تشغيله على الهواتف الفعلية واستخدام أجهزة التتبع ومحولات التشخيص يتطلب [تحقّقًا ميدانيًا](KNOWN-LIMITATIONS.md).

## الأدلة والمجتمع

| أريد أن | الدليل المناسب |
| --- | --- |
| أُعدّ فليت أو أحل مشكلة في التشغيل | [التنزيل والتحقّق](https://ghaylstack.github.io/ghayl-fleet/docs/ar/releases/) · [التشغيل الأول](docs/FIRST-RUN.md) · [تشخيص المشكلات](https://ghaylstack.github.io/ghayl-fleet/docs/ar/troubleshooting/) |
| أدير العمل اليومي | [دليل المستخدم](docs/OPERATOR-GUIDE.md) · [الصلاحيات](https://ghaylstack.github.io/ghayl-fleet/docs/ar/permissions/) · [تقدير موعد الصيانة](https://ghaylstack.github.io/ghayl-fleet/docs/ar/outlook/) |
| أربط فليت بخدمات أخرى | [التكاملات الاختيارية](docs/integrations/README.md) · [الأجهزة](https://ghaylstack.github.io/ghayl-fleet/docs/ar/devices/) · [أمثلة API](https://ghaylstack.github.io/ghayl-fleet/docs/ar/api/) · [عقد API](src/Modules/Fleet/API-CONTRACT.md) |
| أطوّر التطبيق أو أنشره | [دليل التطوير](DEVELOPMENT.md) · [الاختبارات](https://ghaylstack.github.io/ghayl-fleet/docs/ar/testing/) · [دليل العمليات](docs/OPERATIONS.md) · [سجل التغييرات](CHANGELOG.md) |
| أقترح ميزة أو أبلّغ عن مشكلة | [المشكلات](https://github.com/GhaylStack/ghayl-fleet/issues) · [إمكانية الوصول](.github/ACCESSIBILITY.md) · [المساهمة](CONTRIBUTING.md) · [الإبلاغ الخاص عن الثغرات](SECURITY.md) |

بُني غيل فليت على [غيل ستاك](UPSTREAM.md) ويخضع [لترخيص MIT](LICENSE). راجع [الإشعار](NOTICE) و[إشعارات الأطراف الثالثة](THIRD-PARTY-NOTICES.md) لمعرفة حقوق المساهمين.

</div>
