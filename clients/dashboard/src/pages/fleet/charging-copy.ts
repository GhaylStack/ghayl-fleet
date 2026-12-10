import { useTranslation } from "react-i18next";

const copy = {
  title: ["Charging sessions", "جلسات الشحن"],
  intro: ["Record electricity separately from liquid fuel. Times show the original UTC offset.", "سجّل الكهرباء بصورة مستقلة عن الوقود السائل. تُعرض الأوقات بفارق التوقيت الأصلي عن UTC."],
  add: ["Record a session", "تسجيل جلسة"],
  detail: ["Session details", "تفاصيل الجلسة"],
  open: ["View details and history", "عرض التفاصيل والسجل"],
  back: ["Back to sessions", "العودة إلى الجلسات"],
  edit: ["Correct this session", "تصحيح الجلسة"],
  cancel: ["Cancel", "إلغاء"],
  history: ["Revision history", "سجل التعديلات"],
  revision: ["Revision", "الإصدار"],
  recorded: ["Recorded", "وقت التسجيل"],
  actor: ["Recorded by", "سجّلها"],
  source: ["Source", "المصدر"],
  manual: ["Manual entry", "إدخال يدوي"],
  start: ["Start", "بداية الشحن"],
  end: ["End", "نهاية الشحن"],
  energy: ["Energy (kWh)", "الطاقة (kWh)"],
  cost: ["Total cost", "التكلفة الإجمالية"],
  location: ["Location (optional)", "الموقع (اختياري)"],
  place: ["Location", "الموقع"],
  reason: ["Reason for correction", "سبب التصحيح"],
  reasonRequired: ["Enter the reason for this correction.", "أدخل سبب التصحيح."],
  vehicle: ["Choose a vehicle.", "اختر مركبة."],
  eligible: ["Choose an electric or hybrid vehicle that is still in service and within your management scope.", "اختر مركبة كهربائية أو هجينة لم تُخرج من الخدمة وتقع ضمن نطاق إدارتك."],
  timeHint: ["Enter the date, time and UTC offset for each endpoint. Use the device time button to insert the current local time, then adjust it.", "أدخل التاريخ والوقت وفارق التوقيت عن UTC لكل من البداية والنهاية. يمكنك إدراج وقت الجهاز الحالي ثم تعديله."],
  now: ["Use device time", "إدراج وقت الجهاز"],
  example: ["Example", "مثال"],
  period: ["Enter valid times with offsets. The end must follow the start. Both must be in the past or present.", "أدخل وقتين صالحين مع فارق التوقيت. يجب أن تسبق البداية النهاية وألّا يكون أي منهما في المستقبل."],
  amountHint: ["Use up to three decimal places. Enter zero for free charging. Leave the session unsaved if the cost is unknown.", "استخدم ثلاث منازل عشرية على الأكثر. أدخل صفرًا للشحن المجاني. انتظر حتى تعرف التكلفة قبل حفظ الجلسة."],
  amounts: ["Energy must be positive and cost must be zero or higher. Use at most three decimal places and a maximum of 1,000,000,000.", "يجب أن تكون الطاقة موجبة والتكلفة صفرًا أو أكثر. الحد الأقصى مليار لكل قيمة وثلاث منازل عشرية."],
  uncertain: ["Save could not be confirmed. Retry here without changing the values. Before leaving or starting another entry, check the session list and history.", "تعذّر تأكيد الحفظ. أعد المحاولة هنا دون تغيير القيم. راجع الجلسات وسجل التعديلات قبل إنشاء إدخال آخر."],
  conflict: ["The server rejected the change. Return to the latest details and review the history before correcting again.", "رفض الخادم التغيير. ارجع إلى أحدث التفاصيل وراجع السجل قبل التصحيح مجددًا."],
  createConflict: ["Check vehicle eligibility and existing sessions before trying again.", "تحقّق من أهلية المركبة والجلسات المسجّلة قبل المحاولة مجددًا."],
  invalid: ["Check the vehicle, dates, amounts and workspace currency.", "راجع المركبة والتواريخ والقيم وعملة مساحة العمل."],
  saved: ["Session saved.", "حُفظت الجلسة."],
  pending: ["Saving the session…", "جارٍ حفظ الجلسة…"],
  empty: ["No charging sessions are visible in this scope.", "لا توجد جلسات شحن ظاهرة ضمن هذا النطاق."],
  emptyHistory: ["No revisions are available.", "لا توجد تعديلات متاحة."],
  filter: ["Filter by vehicle", "تصفية حسب المركبة"],
  refresh: ["Reload latest details", "تحميل أحدث التفاصيل"],
  retry: ["Retry the same request", "إعادة الطلب نفسه"],
  private: ["Avoid personal details and payment credentials.", "تجنّب البيانات الشخصية وبيانات الدفع السرية."],
} as const;

export function useChargingCopy() {
  const { i18n } = useTranslation("fleet");
  const index = i18n.language.startsWith("ar") ? 1 : 0;
  return (key: keyof typeof copy) => copy[key][index];
}
