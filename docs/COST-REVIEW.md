# Review operating costs without recorded distance

[العربية](#ar) · [Report definitions](../src/Modules/Fleet/API-CONTRACT.md) · [Support limits](../KNOWN-LIMITATIONS.md)

The review panel is available in the dashboard built from this revision. The v1.1.0 ZIP predates this panel.

1. Open **Costs & reports**. Apply the dates you want to inspect. The period follows the workspace time zone.
2. Under **Recorded operating costs**, open **Vehicles with costs but no distance**. The count and subtotal include only visible vehicles with a positive cost and zero recorded distance. The panel disappears while you edit the dates, during refresh or when no vehicles match.
3. Check the explanation by each plate. A parked vehicle can have a service bill without a completed trip. For completed trips with zero distance, check the departure and return readings and the completion date.
4. Use **View source records** if your permissions allow it. Verify the cost and workspace currency before correcting any entries. A temporary assignment alone does not grant owner access.

## How to read the rate

With one completed trip from 1,000 to 1,025 km and OMR 6.250 of costs, the rate is OMR 0.250 per km. If a parked vehicle adds OMR 3.750, the fleet rate becomes OMR 10.000 ÷ 25 km, or OMR 0.400 per km. The parked vehicle has no individual rate. With no distance anywhere, the fleet rate is also unavailable.

The subtotal already contributes to total costs. Do not add it again. This display uses the applied report data and never changes exported amounts, records or odometer readings.

## Explain a change between periods

On the current branch, apply dates and compare with the previous period. Under **What changed by vehicle?**, filter by increases, decreases or unchanged totals. Open a vehicle to compare fuel, charging, maintenance and other expenses. The largest absolute changes come first. Show more to continue through the list.

If fuel rises from OMR 5.000 to 7.000 while service falls from 4.000 to 2.000, the total stays at 9.000. Check unchanged totals to find offsetting changes. A missing charging amount remains unavailable. A recorded zero is shown as zero.

Different row order is safe. A change in vehicle membership or owning unit prevents comparison. Reapply the dates and check your workspace and access if this happens. This view uses the two reports already loaded and leaves exports unchanged.

<a id="ar"></a>

## مراجعة تكاليف التشغيل بلا مسافة مسجّلة

تتوفر لوحة المراجعة عند بناء لوحة التحكم من هذه المراجعة. يسبق ملف الإصدار 1.1.0 إضافة اللوحة.

1. افتح صفحة التكاليف والتقارير وطبّق تواريخ الفترة المطلوبة. يعتمد التقرير المنطقة الزمنية لمساحة العمل.
2. ضمن تكاليف التشغيل المسجّلة، افتح **مركبات لها تكاليف بلا مسافة مسجّلة**. يشمل العدد والمجموع الفرعي المركبات المتاحة لك بتكلفة موجبة ومسافة صفر فقط. تختفي اللوحة عند تعديل التواريخ أو تحديث البيانات أو غياب نتائج مطابقة.
3. راجع التوضيح بجانب لوحة كل مركبة. قد تتحمل مركبة متوقفة تكلفة صيانة دون إكمال رحلة. إذا سُجّلت رحلة مكتملة بمسافة صفر، فتحقّق من قراءتي العدّاد عند المغادرة والعودة وتاريخ إكمال الرحلة.
4. استخدم **عرض السجلات المصدرية** إذا سمحت صلاحياتك. تحقّق من التكلفة وعملة مساحة العمل قبل تصحيح أي قيد. لا يمنح التخصيص المؤقت وحده صلاحية المالك.

### فهم تكلفة الكيلومتر

في رحلة مكتملة ارتفعت فيها قراءة العدّاد من 1,000 إلى 1,025 كم وبلغت التكاليف 6.250 ريالات عُمانية، تصبح التكلفة 0.250 ريال لكل كم. إذا أضافت مركبة متوقفة 3.750 ريالات، أصبحت تكلفة الأسطول 10.000 ريالات مقسومة على 25 كم، أي 0.400 ريال لكل كم. لا تظهر تكلفة الكيلومتر للمركبة المتوقفة. إذا كانت مسافة الأسطول بأكمله صفرًا فلا تظهر له تكلفة لكل كيلومتر أيضًا.

يدخل المجموع الفرعي في الإجمالي مسبقًا، فلا تضفه مجددًا. تستخدم اللوحة بيانات التقرير المطبّق دون تغيير المبالغ المصدَّرة أو السجلات أو قراءات العدّاد.

### تتبّع التغيّر بين فترتين

في نسخة الفرع الحالي، طبّق التواريخ واختر المقارنة بالفترة السابقة. ضمن **ما الذي تغيّر لكل مركبة؟** اعرض المركبات التي ارتفعت تكاليفها أو انخفضت أو بقيت ثابتة. افتح صفّ المركبة لمقارنة الوقود والشحن والصيانة والمصروفات الأخرى. تظهر الفروق الأكبر أولًا بصرف النظر عن اتجاهها، ويمكنك عرض المزيد.

إذا ارتفعت تكلفة الوقود من 5.000 إلى 7.000 ريالات عُمانية وانخفضت الصيانة من 4.000 إلى 2.000، بقي الإجمالي 9.000 ريالات. راجع الإجماليات الثابتة لاكتشاف هذه الفروق المتعاكسة. تظهر تكلفة الشحن المفقودة كقيمة غير متاحة، أما الصفر المسجّل فيظهر صفرًا.

يمكن مقارنة التقريرين حتى لو اختلف ترتيب الصفوف. تتوقف المقارنة إذا تغيّرت مجموعة المركبات أو الوحدة المالكة لإحداها. عندها أعد تطبيق التواريخ وتحقّق من مساحة العمل والصلاحيات. تستخدم اللوحة بيانات التقريرين المحمّلين دون تعديل ملفات التصدير.
