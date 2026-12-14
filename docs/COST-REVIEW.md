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
