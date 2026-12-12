import { useTranslation } from "react-i18next";

const labels = {
  open: ["View maintenance outlook", "عرض تقدير الصيانة"],
  close: ["Hide maintenance outlook", "إخفاء تقدير الصيانة"],
  title: ["Maintenance outlook", "تقدير الصيانة"],
  refresh: ["Refresh outlook", "تحديث التقدير"],
  unavailable: [
    "The outlook is unavailable. Check access or reopen the latest rule.",
    "التقدير غير متاح. تحقّق من الصلاحيات أو أعد فتح أحدث نسخة من القاعدة.",
  ],
  unknown: [
    "The distance estimate could not be determined.",
    "تعذّر تحديد تقدير المسافة.",
  ],
  recorded: ["Recorded thresholds", "حدود الصيانة المسجّلة"],
  independent: [
    "The calendar date, odometer and engine hours are separate triggers. Viewing this estimate changes no rule or work order.",
    "تاريخ الاستحقاق وقراءة عداد المسافة وساعات المحرك شروط مستقلة. عرض التقدير لا يغيّر القاعدة أو أوامر العمل.",
  ],
  date: ["Calendar due date", "تاريخ الاستحقاق المسجّل"],
  dueToday: ["Due today", "مستحق اليوم"],
  daysLeft: ["Days remaining", "الأيام المتبقية"],
  daysPast: ["Days overdue", "أيام التأخير"],
  distanceLeft: ["Distance remaining", "المسافة المتبقية"],
  distancePast: ["Distance beyond threshold", "المسافة بعد تجاوز الحد"],
  hoursLeft: ["Engine hours remaining", "ساعات المحرك المتبقية"],
  hoursPast: ["Engine hours beyond threshold", "ساعات المحرك بعد تجاوز الحد"],
  reached: ["Threshold reached", "بلغت القراءة الحد"],
  target: ["Odometer threshold", "حد عداد المسافة"],
  hours: ["Engine hours threshold", "حد ساعات المحرك"],
  meter: ["Current odometer", "قراءة عداد المسافة الحالية"],
  currentHours: ["Current engine hours", "ساعات المحرك الحالية"],
  unset: ["Not set", "غير محدد"],
  missing: ["Missing reading", "قراءة مفقودة"],
  activeOrder: [
    "This rule has an active work order.",
    "يوجد أمر عمل نشط لهذه القاعدة.",
  ],
  estimate: [
    "Estimated date for the odometer threshold",
    "التاريخ التقديري لبلوغ حد عداد المسافة",
  ],
  caution: [
    "This assumes the observed pace continues from the last reading. Usage can change. Accuracy has not been measured.",
    "يفترض التقدير استمرار معدل الاستخدام المرصود منذ آخر قراءة. قد يتغير الاستخدام ولم تُقَس دقة التقدير.",
  ],
  distance: ["Observed distance", "المسافة المرصودة"],
  rate: ["Average distance per elapsed day", "متوسط المسافة لكل يوم من الفترة"],
  first: ["First trip reading", "أول قراءة للرحلات"],
  last: ["Last trip reading", "آخر قراءة للرحلات"],
  evidence: ["Sources and limits", "المصادر والحدود"],
  asOf: ["Calculated at", "وقت الحساب"],
  start: ["Window begins", "بداية الفترة"],
  rule: ["Rule", "القاعدة"],
  vehicle: ["Vehicle", "المركبة"],
  revision: ["Revision", "الإصدار"],
  trips: ["Completed trip records returned", "سجلات الرحلات المكتملة المعروضة"],
  maintenance: [
    "Completed maintenance records returned",
    "سجلات الصيانة المكتملة المعروضة",
  ],
  trip: ["Trip", "رحلة"],
  service: ["Maintenance", "صيانة"],
  sources: [
    "Inspect source readings and revisions",
    "عرض قراءات المصادر وإصداراتها",
  ],
  limits: [
    "Only completed records visible to you are considered. The 90-day window needs at least three continuous trips spanning seven days or more. The last trip must have ended within seven days.",
    "يقتصر الحساب على السجلات المكتملة المتاحة لك. يلزم خلال فترة التسعين يومًا تسلسل متصل من ثلاث رحلات على الأقل يمتد سبعة أيام أو أكثر، وأن تكون آخر رحلة قد انتهت خلال الأيام السبعة الماضية.",
  ],
  cap: [
    "The limit is 256 records per source type. One extra row can signal overflow. Returned counts may be partial.",
    "الحد 256 سجلًا لكل نوع من المصادر. قد يظهر سجل إضافي للدلالة على تجاوز الحد، وقد تكون الأعداد المعروضة جزئية.",
  ],
  method: [
    "The calculation divides the change in trip readings by elapsed days, including idle time. Maintenance readings check consistency. They add no distance. The estimate stops at the observed distance horizon.",
    "يُقسم فرق قراءات الرحلات على عدد الأيام المنقضية بما فيها فترات التوقف. تُستخدم قراءات الصيانة للتحقق من الاتساق ولا تضيف مسافة. لا يُقدَّر موعد بلوغ الحد إذا زادت المسافة المتبقية على المسافة المرصودة.",
  ],
  methodLabel: ["Calculation method", "طريقة الحساب"],
  ai: ["AI analysis is unavailable.", "تحليل الذكاء الاصطناعي غير متاح."],
  from: ["Start", "البداية"],
  to: ["End", "النهاية"],
  closed: ["Completion", "الإكمال"],
} as const;

const reasons = {
  inactive: [
    "The rule is disabled or the vehicle is retired.",
    "القاعدة معطّلة أو المركبة خارج الخدمة نهائيًا.",
  ],
  "no-distance-threshold": [
    "No odometer threshold is set for this rule.",
    "لم يُحدَّد حد لعداد المسافة في هذه القاعدة.",
  ],
  "threshold-reached": [
    "The recorded odometer has already reached the threshold.",
    "بلغ عداد المسافة المسجّل الحد بالفعل.",
  ],
  "coverage-limit": [
    "There are too many source records for a complete estimate.",
    "تجاوز عدد السجلات الحد الذي يسمح بحساب تقدير مكتمل.",
  ],
  "too-few-trips": [
    "Fewer than three completed trips are available.",
    "عدد الرحلات المكتملة المتاحة أقل من ثلاث.",
  ],
  "invalid-source": [
    "A source record is duplicated or has an invalid identifier or revision.",
    "يوجد سجل مصدر مكرر أو معرّفه أو إصداره غير صالح.",
  ],
  "missing-reading": [
    "A source record lacks a time or odometer reading.",
    "ينقص أحد السجلات وقت أو قراءة عداد.",
  ],
  "conflicting-readings": [
    "The dates or odometer readings are inconsistent or outside the window.",
    "التواريخ أو قراءات العداد غير متسقة أو خارج الفترة.",
  ],
  "discontinuous-trips": [
    "Trip times overlap or consecutive odometer readings do not match.",
    "تتداخل أوقات الرحلات أو لا تتطابق قراءات العداد المتتابعة.",
  ],
  "current-reading-mismatch": [
    "The latest trip reading differs from the current odometer.",
    "تختلف قراءة آخر رحلة عن قراءة العداد الحالية.",
  ],
  "short-history": [
    "The observed trips span less than seven days.",
    "تمتد الرحلات المرصودة لأقل من سبعة أيام.",
  ],
  "stale-history": [
    "The latest completed trip is more than seven days old.",
    "مضى أكثر من سبعة أيام على آخر رحلة مكتملة.",
  ],
  "no-distance": [
    "The recorded trips show no change in distance.",
    "لا تُظهر الرحلات المسجّلة تغيرًا في المسافة.",
  ],
  "beyond-observed-horizon": [
    "The remaining distance exceeds the distance observed.",
    "المسافة المتبقية أكبر من المسافة المرصودة.",
  ],
  "needs-new-reading": [
    "The projected crossing has passed. A newer reading is needed.",
    "مضى الموعد التقديري لبلوغ الحد. يلزم تسجيل قراءة أحدث.",
  ],
} as const;

export function useOutlookCopy() {
  const { i18n } = useTranslation("fleet");
  const index = i18n.language.startsWith("ar") ? 1 : 0;
  return {
    t: (key: keyof typeof labels) => labels[key][index],
    reason: (status: string) =>
      Object.hasOwn(reasons, status)
        ? reasons[status as keyof typeof reasons][index]
        : labels.unknown[index],
  };
}
