# Ghayl Fleet v1.0.0 · Support limits / حدود الدعم

The stable distribution covers the Arabic and English web app and server. The verified local path uses Docker Engine with Linux x86-64 containers and Compose v2 on Ubuntu under WSL2. Use [first run](docs/FIRST-RUN.md) to start locally. The Windows launcher targets Docker Desktop with Linux containers. Launcher checks alone do not establish equivalent installation coverage on Windows or macOS.

يشمل الإصدار المستقر الويب والخادم باللغتين العربية والإنجليزية. جرى التحقق محليًا من Docker Engine مع حاويات Linux بمعمارية x86-64 وCompose v2 على Ubuntu ضمن WSL2. راجع [التشغيل الأول](docs/FIRST-RUN.md). يحتاج مشغّل Windows إلى Docker Desktop بحاويات Linux. تختلف تغطية فحوص المشغّل عن اختبار التثبيت الكامل على Windows أو macOS.

## Devices and external services / الأجهزة والخدمات الخارجية

Each field or platform test below is **deferred because its prerequisite is unavailable**. These integrations are outside the stable support scope. The core product needs no paid provider.

كل اختبار ميداني أو خاص بمنصة أدناه **مؤجل لعدم توفر المتطلب**. هذه التكاملات خارج نطاق الدعم المستقر. لا يحتاج التشغيل الأساسي إلى مزوّد مدفوع.

| Path / المسار | Available checks / ما جرى فحصه | Missing prerequisite / المتطلب غير المتوفر |
| --- | --- | --- |
| Android | Debug x86-64 emulator, synthetic encrypted queue across a cold start / محاكي وبيانات اصطناعية لقائمة انتظار مشفّرة بعد إعادة التشغيل | Physical phone, signing and native offline sync checks / هاتف فعلي وتوقيع وفحص المزامنة الأصلية |
| iOS | Source and development checks only / المصدر وفحوص التطوير | macOS, Xcode, iOS Simulator and a physical device for biometric, signing and offline tests / بيئة Mac وXcode ومحاكي وجهاز فعلي لاختبار البصمة والتوقيع والعمل دون اتصال |
| GPS / Traccar | Local service with synthetic positions / خدمة محلية بمواقع اصطناعية | Authorized tracker and mapped device, provider credentials and current consent / جهاز تتبع مصرّح بربطه وحساب مزوّد وموافقة سارية |
| Routing / التوجيه | Local OSRM with synthetic journeys / محرك OSRM محلي برحلات اصطناعية | Licensed regional map data and field route checks / بيانات خرائط مرخّصة للمنطقة وفحص ميداني للمسارات |
| OBD-II, driver and predictive analytics / التشخيص وتحليلات القيادة والتنبؤ | Synthetic scenarios only / سيناريوهات اصطناعية | Compatible reader and vehicle, authorized readings and representative history / قارئ ومركبة متوافقان وقراءات مصرّح بها وسجل فعلي كافٍ |
| Fuel cards and charging providers / بطاقات الوقود ومزوّدو الشحن | Entered records and CSV workflows / سجلات مدخلة وملفات CSV | Approved accounts, provider data and reconciliation rules / حسابات وبيانات وقواعد مطابقة معتمدة |

The ZIP contains native source, without signed mobile installers. Keep external connections disabled until you configure the provider endpoint, authorized credentials and access scope, and verify data retention and consent. No live traffic, automatic diagnostic decisions or provider feeds are included in the default installation.

تضم الحزمة مصدر تطبيق الجوال دون ملفات تثبيت موقّعة. أبقِ الاتصال الخارجي معطّلًا حتى تضبط عنوان خدمة المزوّد وبيانات الاتصال والصلاحيات وتتحقق من الموافقات وسياسة الاحتفاظ بالبيانات. لا توفّر الإعدادات الافتراضية حركة مرور مباشرة أو قرارات تشخيص تلقائية أو تغذية من المزوّدين.

## Recorded data / السجلات

- One-shot service reminders and recurring maintenance rules are separate records. Recurring rules create work orders when recorded date/km/hour bounds are reached. Their registered schedule is every five minutes when job infrastructure is running and applies to active, unexpired tenants. This is not sensor ingestion or autonomous workshop execution. Paused rules stop new generation. Active orders still require an operator's completion and safety checks.
- Electric and hybrid vehicles can record charging sessions, energy in kWh and actual charging cost. Corrections keep a revision history. The dashboard separates charging energy and cost from liquid fuel. Automatic charging-provider feeds remain outside the available integration.
- Reports summarize recorded liquid fuel, charging, completed work-order actual totals and additional expense categories in the workspace currency. Cost per kilometre uses visible completed-trip readings and is unavailable without recorded distance. Depreciation, exchange-rate conversion, tax accounting and complete ownership valuation require separate systems.
- Expense dates use the workspace's calendar day and cannot be future dates. Monetary inputs support three decimal places. Currency changes are locked after financial records exist. Correcting an expense requires the current revision and owner-level Manage scope.
- Vehicle and part warranty records calculate scheduled, active, expiring and expired states from entered dates and recorded odometers. Check actual coverage with the warranty provider. Part warranty odometer checks require an associated vehicle. The serialized tire register covers tire provenance and fitment history.
- Workspace-level records and records assigned to an organizational unit have distinct visibility rules. Grant workspace-wide access only where needed.

- Guided setup progress and vehicle CSV column mappings stay in the current browser for the signed-in user and workspace. Operational settings persist on the server. Saved mappings contain column names and field assignments only.
- Vehicle CSV imports require UTF-8, up to 1 MB and 500 rows, kilometres and engine hours, and `YYYY-MM-DD` dates. Preview and validate before committing. Workbook import, automatic unit inference and bulk updates are outside this workflow.

تعمل الصيانة الدورية وفق التواريخ وقراءات العداد وساعات التشغيل المسجلة. إيقاف القاعدة يمنع توليد أوامر جديدة ويُبقي الأوامر المفتوحة. تعرض الضمانات حالة محسوبة من السجلات ويحدد المزوّد التغطية الفعلية. تفصل التقارير الوقود عن الشحن الكهربائي وتستخدم عملة مساحة العمل. تتطلب تكلفة الكيلومتر مسافة مسجّلة لرحلات مكتملة، ولا تشمل التقارير تلقائيًا الإهلاك أو الضرائب أو تحويل العملات.

تبقى قوالب ربط أعمدة CSV وموضع الإعداد الموجّه في المتصفح لكل حساب ومساحة عمل. تُحفظ إعدادات التشغيل في الخادم. لاستيراد المركبات استخدم ملف UTF-8 حتى 1 ميغابايت و500 صف، بالكيلومترات وساعات التشغيل وتواريخ `YYYY-MM-DD`. عاين الصفوف وتحقّق منها قبل الحفظ.

## Deployment / النشر

Local mail goes to Mailpit. For network deployments configure TLS, exact origins, storage and a working mail provider. PDF export uses the included browser runtime. Preserve the distribution's permissions and isolation. Back up all tenant databases, files, keys and configuration together. Rehearse recovery in a separate environment, including any external stores. [Operations](docs/OPERATIONS.md)

يستقبل Mailpit البريد المحلي. للنشر على الشبكة اضبط TLS والعناوين المسموح بها والتخزين ومزوّد البريد. يستخدم تصدير PDF المتصفح المضمّن، فحافظ على الصلاحيات والعزل. انسخ قواعد بيانات جميع مساحات العمل والملفات والمفاتيح والإعدادات معًا، واختبر الاستعادة في بيئة منفصلة تشمل أي تخزين خارجي. [العمليات](docs/OPERATIONS.md)
