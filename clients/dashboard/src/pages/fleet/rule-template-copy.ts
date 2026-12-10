import { useTranslation } from "react-i18next";
const en = {
  title: "Service template for this rule",
  show: "Review service template",
  hide: "Hide service template",
  owner: "Vehicle owner",
  shared: "Workspace-wide",
  unknown: "Owner unavailable",
  source: "Template source",
  version: "Published version",
  none: "No template decision recorded.",
  copy: "Independent copy",
  follow: "Follow a version",
  mode: "How to apply",
  history:
    "A copy or detached rule keeps independent values. Following pins one version until you explicitly advance or detach.",
  redacted:
    "Source details are unavailable for the current owner. You cannot advance this version.",
  view: "Read only. Changes require maintenance permission for the vehicle owner.",
  manage:
    "Maintenance controls are available. The server checks the current owner again when you confirm.",
  missing:
    "The current rule or its permissions could not be verified. Reopen the record to refresh.",
  blocked:
    "An active work order prevents applying or advancing a version. Detaching keeps the current values.",
  choose: "Choose an option",
  empty: "No eligible templates on this page.",
  noVersion: "No eligible versions on this page.",
  change: "Apply this version",
  advance: "Advance to this version",
  detach: "Detach and keep current values",
  confirmDetach:
    "Stop following this version and retain all rule values and due thresholds.",
  confirm: "I have reviewed the changes to this rule.",
  saved: "Maintenance rule updated. Reopen it to review the saved thresholds.",
  failed:
    "The update could not be confirmed. Reopen the rule and check its revision and owner before trying again.",
  conflict:
    "The rule, source version or work order changed, or the vehicle is retired. Reopen the rule and review the current state.",
  definition:
    "Applying replaces the rule name, intervals, priority and operating restriction. Its enabled or paused state stays unchanged.",
  schedule:
    "Optional next thresholds. Blank fields keep existing thresholds for unchanged intervals. Changed intervals use the last completion when available, otherwise today or the current meter. Removed intervals lose their thresholds.",
  date: "Next date",
  km: "Next odometer (km)",
  hours: "Next engine hours",
  days: "Days",
  distance: "Kilometres",
  runtime: "Engine hours",
  priority: "Priority",
  blocks: "Blocks operation",
  yes: "Yes",
  no: "No",
  revision: "Rule revision",
  current: "Recorded decision",
  invalid: "Check the next thresholds.",
  pending: "Saving…",
  same: "Choose a newer published version of this template.",
  low: "Low",
  normal: "Normal",
  high: "High",
  critical: "Critical",
  sourceMissing:
    "The scoped template is unavailable. Reopen the rule before applying a version.",
};
const ar: typeof en = {
  title: "قالب الصيانة لهذه القاعدة",
  show: "مراجعة قالب الصيانة",
  hide: "إخفاء قالب الصيانة",
  owner: "الوحدة المالكة للمركبة",
  shared: "على مستوى مساحة العمل",
  unknown: "تعذّر تحديد المالك",
  source: "مصدر القالب",
  version: "الإصدار المنشور",
  none: "لا يوجد قرار مسجل بشأن القالب.",
  copy: "نسخة مستقلة",
  follow: "متابعة إصدار",
  mode: "طريقة التطبيق",
  history:
    "تحتفظ النسخة المستقلة والقاعدة المفصولة بقيمهما. تثبت المتابعة إصدارًا واحدًا حتى تختار ترقيته أو فصله.",
  redacted: "تفاصيل المصدر غير متاحة للمالك الحالي. لا يمكن ترقية هذا الإصدار.",
  view: "للقراءة فقط. يتطلب التعديل صلاحية الصيانة لدى الوحدة المالكة للمركبة.",
  manage:
    "أدوات الصيانة متاحة. يتحقق الخادم مجددًا من صلاحية المالك الحالي عند التأكيد.",
  missing:
    "تعذّر التحقق من القاعدة الحالية أو الصلاحيات. أعد فتح السجل للتحديث.",
  blocked:
    "يمنع أمر العمل النشط تطبيق إصدار أو ترقيته. يحتفظ الفصل بالقيم الحالية.",
  choose: "اختر من القائمة",
  empty: "لا توجد قوالب مؤهلة في هذه الصفحة.",
  noVersion: "لا توجد إصدارات مؤهلة في هذه الصفحة.",
  change: "تطبيق هذا الإصدار",
  advance: "الترقية إلى هذا الإصدار",
  detach: "فصل القالب والاحتفاظ بالقيم الحالية",
  confirmDetach:
    "إيقاف متابعة الإصدار مع الاحتفاظ بجميع قيم القاعدة وحدود الاستحقاق.",
  confirm: "راجعت تغييرات هذه القاعدة.",
  saved: "حُدّثت قاعدة الصيانة. أعد فتحها لمراجعة حدود الاستحقاق المحفوظة.",
  failed:
    "تعذّر تأكيد التحديث. أعد فتح القاعدة وتحقق من مراجعتها ومالكها قبل المحاولة مجددًا.",
  conflict:
    "قد تكون القاعدة أو نسخة المصدر أو أمر العمل قد تغيّرت، أو أُخرجت المركبة من الخدمة نهائيًا. أعد فتح القاعدة وراجع حالتها.",
  definition:
    "يستبدل التطبيق اسم القاعدة والفواصل والأولوية وقيد التشغيل. تبقى حالة التفعيل أو الإيقاف كما هي.",
  schedule:
    "حدود الاستحقاق التالية اختيارية. عند ترك الحقول فارغة تبقى الحدود للفواصل التي لم تتغير. تُحسب الفواصل المتغيرة من آخر إنجاز متاح، وإلا فمن تاريخ اليوم أو قراءة العداد الحالية. تُحذف حدود الفواصل المُزالة.",
  date: "التاريخ التالي",
  km: "قراءة العداد التالية (كم)",
  hours: "ساعات المحرك التالية",
  days: "الأيام",
  distance: "الكيلومترات",
  runtime: "ساعات المحرك",
  priority: "الأولوية",
  blocks: "يمنع التشغيل",
  yes: "نعم",
  no: "لا",
  revision: "مراجعة القاعدة",
  current: "القرار المسجل",
  invalid: "تحقق من حدود الاستحقاق التالية.",
  pending: "جارٍ الحفظ…",
  same: "اختر إصدارًا منشورًا أحدث من القالب نفسه.",
  low: "منخفضة",
  normal: "عادية",
  high: "مرتفعة",
  critical: "حرجة",
  sourceMissing:
    "القالب غير متاح ضمن النطاق الحالي. أعد فتح القاعدة قبل تطبيق أي إصدار.",
};
export function useRuleCopy() {
  const { i18n } = useTranslation();
  const arabic = i18n.language.startsWith("ar");
  return { c: arabic ? ar : en, arabic };
}
