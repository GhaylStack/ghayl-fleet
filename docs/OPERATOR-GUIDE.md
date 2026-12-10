# Fleet operator guide · دليل التشغيل

## First workspace

Use the workspace identifier and account supplied by your administrator to sign in to Dashboard. A new installation first creates that workspace through [Admin](OPERATIONS.md#create-the-first-workspace); the root platform account belongs in Admin.

Choose Personal, Team or Organization. Confirm currency, time zone and units before importing data. Personal use may omit driver assignment and approvals; shared teams can require them. Organizational units are optional for simple workspaces. Tenant isolation always remains active.

The guided setup extension is being validated alongside this release. Its design saves operational settings through the normal Fleet settings API; its progress/checkpoint is local to this browser and the signed-in tenant/user. It does not provision a tenant or grant permissions. Until its acceptance is recorded, the direct Settings path above remains the documented starting point.

ابدأ من الإعدادات وحدد نمط الاستخدام والعملة والمنطقة الزمنية ووحدة المسافة. أضف مركبة واحدة وجرّب دورة تشغيلها كاملة قبل استيراد بقية البيانات. لا تحتاج إدارة مركبتك الشخصية إلى هيكل إداري كامل.

## Vehicles and people

Use a unique internal code and registration for every vehicle. Ownership, current assignment, technical readiness and booking availability describe different facts. Keep registration, insurance and driver-license dates current.

Review CSV rows before import. Fix errors before submitting. The server validates the entire batch before saving. CSV export follows the user's scope and escapes spreadsheet formula prefixes.

The reusable column-mapping extension is also under acceptance. It uses UTF-8 CSV, at most 1 MB and 500 rows, with canonical km/engine-hour values and `YYYY-MM-DD` dates. It preserves the existing preview, server validation and explicit import confirmation. Saved mappings contain column names and field assignments only, stored in this browser for the current tenant/user; they do not save CSV rows or synchronize between devices. Choosing an organizational owner applies it to the imported batch; leaving it empty creates workspace-shared records under the normal permission rules.

راجع المعاينة وأخطاء الصفوف قبل الاستيراد. قوالب ربط الأعمدة الجاري قبولها لهذه النسخة تحفظ أسماء الأعمدة وربطها في المتصفح لحسابك ومساحة عملك، ولا تحفظ الصفوف أو تنقل القالب تلقائيًا إلى جهاز آخر. يبقى التحقق النهائي والحفظ في الخادم.

A QR code opens the authenticated vehicle record. It is a shortcut, not a public access token. Grant access through roles; never put credentials in a QR code.

## Journeys and assignments

Create a journey with start/end time. Obtain approval when required and allocate a vehicle and driver according to policy. The server checks overlapping reservations and readiness. A vehicle that becomes unsafe can be blocked at departure even if previously scheduled.

Enter actual odometer readings at start and completion. Temporary assignment records custody and dates without changing ownership. Return it when custody ends.

عند رفض الحجز، راجع السبب: تعارض زمني، مركبة غير جاهزة، سائق غير متاح أو مستند منتهي وفق سياسة مساحة العمل. صحح السبب ثم أعد المحاولة.

## Inspection and maintenance

Record pass, fail and not-applicable checks honestly. Follow actionable defects through the linked work order. Closing an order must reflect actual completed work and the appropriate technical decision.

Set service thresholds by date, odometer or engine hours. Record completion and review overdue items before allocation.

For repeated work, create a recurring maintenance rule with a day, kilometre or engine-hour interval. You may set its first due bound explicitly; otherwise it starts from today's local date/current readings plus the interval. Any reached bound makes an enabled rule due. The background job is scheduled every five minutes when the job service is running; an operator with Maintain permission can also run due rules manually.

One due rule has one active generated work order. Complete the actual work, enter the current odometer and engine hours when required, and perform the existing safety confirmation. Completion calculates the next cycle from those actual completion values. Pausing a rule prevents future generation without cancelling active work. Cancelling a generated order leaves the rule enabled unless you also pause it; a later due run can create a replacement.

لصيانة متكررة، حدد فترة بالأيام أو الكيلومترات أو ساعات المحرك. تنشئ القاعدة المستحقة أمر عمل فعليًا واحدًا، ثم يبدأ حساب الدورة التالية من تاريخ الإنجاز والقراءات المسجلة. إيقاف القاعدة مؤقتًا يمنع الإنشاء القادم؛ إلغاء أمر العمل وحده لا يوقف القاعدة. لا تغلق أمرًا لم يُنفَّذ ولا تعتبر إنشاءه إثباتًا لإصلاح المركبة.

Create a service template version, review its intervals and publish it. Open the maintenance rule to copy a published version or follow it. Inspect changed fields before advancing a followed version. Changes to the library take effect in a following rule after the operator advances it.

أنشئ إصدارًا لقالب الصيانة وراجع الفترات قبل نشره. افتح قاعدة الصيانة لنسخ إصدار منشور أو متابعته. قبل ترقية قاعدة تتبع قالبًا، راجع الحقول التي تغيّرت. يسري الإصدار الجديد على القاعدة بعد اعتماد الترقية فيها.

## Booking calendar · تقويم الحجوزات

In **Trips**, open **Booking calendar** to inspect scheduled and active bookings visible to your role. Choose up to 31 inclusive UTC dates. Dispatch operators can check one eligible vehicle or driver over a precise UTC interval. The result reflects overlapping bookings while protecting their details, and scheduling checks the current state again on save.

افتح **تقويم الحجوزات** من **الرحلات** للاطلاع على الحجوزات المجدولة والجارية ضمن صلاحياتك. اختر ما يصل إلى 31 يومًا بتوقيت UTC بما فيها اليوم الأخير. يمكن لمسؤولي التوجيه التحقق من توفر مركبة أو سائق مؤهل خلال فترة محددة بتوقيت UTC. تظهر نتيجة التداخل مع حماية تفاصيل الحجز، ويتحقق النظام مجددًا من الوضع عند حفظ الجدولة.

## Fuel, parts and cost

Read the unit labels. Persistence uses kilometres and litres, with configured presentation conversion. Enter actual quantities and costs; sensor and fuel-card feeds are not connected automatically.

Use receipts, issues, returns and justified adjustments to retain stock history. Link issues to work orders where applicable. Concurrent updates must not produce negative inventory. Reports reflect recorded costs in the selected period and workspace currency.

Use **Charging sessions** for electric and hybrid vehicles. Record start and end times, kWh, actual cost and a unique transaction reference. Enter zero for a free session. Open the session history to review a correction. Charging energy and cost have separate report columns.

استخدم **جلسات الشحن** للمركبات الكهربائية والهجينة. سجّل وقت البداية والنهاية والطاقة بالكيلوواط ساعة والتكلفة الفعلية ومرجع معاملة فريدًا. أدخل صفرًا للشحن المجاني. راجع التصحيحات من سجل الجلسة. تظهر طاقة الشحن وتكلفته في أعمدة منفصلة بالتقارير.

For a batch, open **Import charging sessions**, select an authorized vehicle, and download the CSV template. Enter up to 100 sessions with a unique transaction UUID per row, explicit UTC offsets, and the actual cost in the workspace currency. The optional location field may be empty. **Validate batch** checks all rows without saving. Review the new and existing counts before **Confirm import**. Keep the same UUIDs when retrying an unchanged file. Correct an existing session from its revision history.

لاستيراد دفعة، افتح **استيراد جلسات الشحن** واختر مركبة ضمن صلاحياتك ونزّل قالب CSV. أدخل حتى 100 جلسة، بمعرّف UUID فريد لكل صف وفارق توقيت صريح عن UTC والتكلفة الفعلية بعملة مساحة العمل. يمكن ترك الموقع فارغًا. يفحص **التحقق من الدفعة** جميع الصفوف دون حفظها. راجع عدد الجلسات الجديدة والمسجلة قبل **تأكيد الاستيراد**. احتفظ بالمعرّفات نفسها عند إعادة محاولة الملف دون تعديل. صحّح الجلسات المحفوظة من سجل التعديلات.

In purchasing, create and approve the order before entering the quantities actually received. A partial receipt leaves the remainder open. Reverse an incorrect receipt through its own record and reconcile outstanding issues in the stock ledger.

أنشئ أمر الشراء واعتمده قبل تسجيل الكميات المستلمة فعليًا. يبقى المتبقي مفتوحًا بعد الاستلام الجزئي. اعكس الاستلام الخاطئ من سجله وراجع عمليات الصرف القائمة في سجل المخزون.

Record other vehicle expenses in the additional ledger:

| Category | الفئة |
| --- | --- |
| Insurance | التأمين |
| Registration | التسجيل والرسوم المرتبطة به |
| Tolls | رسوم الطرق |
| Parking | مواقف المركبات |
| Lease | الإيجار |
| Acquisition | الشراء |
| Other | مصروف آخر |

Enter the actual incurred date, final positive amount, vendor/reference and useful notes. Currency must match workspace settings; future dates and values beyond three decimal places are rejected. Fuel belongs in fuel entries, and a work order's completion cost includes its parts. Do not enter either total again as an additional expense. Owner-level Manage permission is required to create or correct expenses; a temporary vehicle assignment does not grant that authority.

The cost summary combines recorded fuel and charging costs, completed work-order actual totals and these additional expenses for the selected period, vehicle and unit. The calculation uses recorded charges and excludes open estimates and stock movements. Cost per kilometre requires recorded completed-trip distance. Acquisition costs, tax and currency conversion require separate accounting.

أدخل المصروف الفعلي وتاريخه ومرجعه مرة واحدة. تكلفة إكمال أمر الصيانة هي الإجمالي الذي أدخلته بما فيه القطع؛ لا تضف حركة المخزون أو الوقود مرة أخرى إلى سجل المصروفات. تكلفة الكيلومتر مبنية على المسافة المسجلة للمهام المكتملة، وتظهر غير متاحة عند غياب المسافة. اختر العملة قبل تسجيل البيانات المالية؛ وجودها يمنع تغيير العملة دون معالجة صريحة للبيانات.

Open **Fleet → Reports**, apply the dates and choose CSV, XLSX or PDF for the activity summary or the cost breakdown. Export requires Fleet View and Reporting View and Export permissions. The server applies current record visibility and the report’s row limits each time. If there are too many vehicles, open the Report center and select an organizational unit. Cost exports retain workspace currency, actual charging energy and costs, and a blank cost per kilometre when recorded distance is missing.

افتح **الأسطول ← التقارير** وطبّق الفترة ثم اختر CSV أو XLSX أو PDF لملخص النشاط أو تفاصيل التكاليف. يتطلب التصدير صلاحية عرض الأسطول وصلاحيتي عرض التقارير وتصديرها. يطبق الخادم صلاحيات السجلات الحالية وحدود صفوف التقرير عند كل تصدير. إذا تجاوز عدد المركبات الحد، افتح مركز التقارير واختر وحدة تنظيمية. يتضمن ملف التكاليف عملة مساحة العمل وطاقة الشحن وتكلفته الفعليتين، وتبقى تكلفة الكيلومتر فارغة عند غياب مسافة مسجّلة.

The cost report can compare one vehicle’s recorded costs with an optional straight-line depreciation estimate. Enter the basis, residual value, and inclusive service dates. The estimate allocates the difference across service days and stays in the current report session.

يمكنك مقارنة التكاليف المسجلة لمركبة واحدة بتقدير إهلاك اختياري بطريقة القسط الثابت. أدخل أساس الإهلاك والقيمة المتبقية وتاريخَي بدء الخدمة ونهايتها. يوزّع التقدير الفرق على أيام الخدمة بما فيها اليومان الأول والأخير، ويظل في جلسة التقرير الحالية.

## Warranties · الضمانات

Record a vehicle or part warranty with its provider, title, policy reference and actual policy notes. At least one expiry date or odometer limit is required. A part warranty may also identify a vehicle for mileage comparison; a mileage limit always requires that vehicle, and both resources must share organizational scope.

| Status | Meaning / المعنى |
| --- | --- |
| Scheduled / مجدول | The start date has not arrived and no recorded bound is exhausted / لم يبدأ تاريخ الضمان ولم يُستنفد حد مسجل |
| Active / سارٍ وفق الحدود المسجلة | Started and within the recorded date/km bounds / بدأ وما زال ضمن الحدود المسجلة |
| Expiring / يقترب من الحد | Within the configured date/km warning window / اقترب من حد التاريخ أو العداد |
| Expired / تجاوز الحد | Expiry day has passed or the recorded odometer reached the limit / انتهى يوم الصلاحية أو بلغ العداد الحد |

Expiry is inclusive through the workspace-local expiry date. Date warnings use the workspace's reminder days; distance warnings use the record's warning distance, initially 1,000 km. Readings updated by normal vehicle operations recalculate the status. Remaining days/km may be negative after a limit is exceeded.

تحقق من وثيقة المزود قبل طلب الإصلاح تحت الضمان. الحالة والتنبيه يصفان التاريخ وقراءة العداد المسجلين؛ لا يؤكدان تغطية عطل أو موافقة المزود تلقائيًا. ملاحظات التغطية نص أدخله المستخدم وليست قرارًا آليًا.

Check the provider's actual terms before requesting a covered repair. Status and warnings describe the recorded bounds; they do not confirm a claim, diagnose a failure or obtain provider approval.

## Tire fitment · تركيب الإطارات

Open a vehicle and select **Tires**. With Fleet Maintain permission, register the serial with either a one-unit stock issue in the owning unit or an external reference. Find an unmounted tire by serial and install it at a position code such as `A1-L`. Use Latin letters, digits and hyphens, starting with a letter or digit.

Move a tire, swap two visible mounted positions or remove a tire as needed. The tire stays in the serialized register after removal. Open an active work order and choose **Record tire fitment** to associate the change with that order. Refresh when the record changes, then review the current positions before resubmitting. Tire history records the position, revision, provenance and linked order when available.

افتح المركبة واختر **الإطارات**. بصلاحية الصيانة، سجّل الرقم التسلسلي واربط حركة صرف لوحدة واحدة من الوحدة المالكة أو أدخل مرجعًا خارجيًا. ابحث عن إطار غير مركّب برقمه، ثم ركّبه في موضع مثل `A1-L`. ابدأ الرمز بحرف لاتيني أو رقم واستخدم الأحرف اللاتينية والأرقام والشرطات.

يمكنك نقل إطار أو تبديل موضعي إطارين ظاهرين أو فك إطار. يبقى الإطار في السجل بعد فكه. افتح أمر عمل نشطًا واختر **تسجيل تركيب الإطارات** لربط التغيير به. حدّث العرض إذا تغيّر السجل وراجع المواضع الحالية قبل إعادة الإرسال. يعرض سجل الإطار الموضع والمراجعة والمصدر وأمر العمل المرتبط عند توفره.

## Access and corrections

An administrator grants Fleet permissions and organizational scope. If a record is absent, check the active workspace and your scope before recreating it. On a revision conflict, reload the record, review the intervening change and reapply the intended edit.

Do not put real records in demo tenants or share account credentials. Report suspected unauthorized access privately as described in [SECURITY.md](../SECURITY.md). [Feature status](marketing/feature-status.md) and [Delivery status](DELIVERY-STATUS.md) distinguish current implementation from completed acceptance evidence.
