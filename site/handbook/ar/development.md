# التطوير باستخدام Aspire

ابنِ التطبيق من المصدر وحدّد الملفات المسؤولة عن الميزة التي تريد تعديلها.

## تجهيز المصدر

استخدم إصدار SDK في `global.json` وهو 11.0.101 مع أحدث تصحيح، ونسخة Node.js متوافقة مع الواجهتين `^20.19.0 || >=22.13.0` وnpm وDocker. نفّذ من جذر المصدر.

```sh
npm ci --prefix clients/admin
npm ci --prefix clients/dashboard
dotnet restore src/GhaylFleet.slnx
dotnet build src/GhaylFleet.slnx -c Release --no-restore
dotnet run --project src/Host/GhaylFleet.AppHost --launch-profile https
```

اقرأ العناوين المخصّصة من Aspire واحصر حسابات التطوير في بيئة معزولة. يتوفر فليت كتطبيق مع مصدره. يتيح [التشغيل عبر Docker](quickstart.md) استخدامه دون أداة لتوليد المشاريع.

## تتبّع ميزة

ابدأ من `clients/dashboard/src/pages/fleet`. تتبّع الطلب عبر `clients/dashboard/src/api` إلى `src/Modules/Fleet`. حدّث العقود وتوثيق الواجهة البرمجية وملفات اللغتين معًا. ضع تغييرات المخطط الصريحة في `src/Host/GhaylFleet.Migrations.PostgreSQL/Fleet`.

## اختبار التغيير

جرّب عملية مسموحة وأخرى خارج النطاق وتعارض نسختين. نفّذ [فحوص التطوير](testing.md).
