import { useTranslation } from "react-i18next";

const labels = {
  title: ["Driving estimate", "تقدير مسار القيادة"],
  unavailable: [
    "No estimate is available. Check approved routing coverage with your administrator. You can continue planning manually.",
    "لا يتوفر تقدير. تحقّق من نطاق التغطية المعتمد مع المسؤول. يمكنك مواصلة التخطيط يدويًا.",
  ],
  coverage: [
    "Mutrah, Oman · Partial street coverage, 9 Dec 2026. No live traffic, navigation or stop optimization.",
    "مطرح، عُمان · تغطية جزئية للشوارع بتاريخ ٩ ديسمبر ٢٠٢٦. لا يشمل التقدير حركة المرور المباشرة أو الملاحة أو تحسين ترتيب المحطات.",
  ],
  bounds: [
    "Use latitudes 23.607 to 23.632 and longitudes 58.548 to 58.581.",
    "أدخل خط عرض من 23.607 إلى 23.632 وخط طول من 58.548 إلى 58.581.",
  ],
  checking: ["Checking road coverage…", "جارٍ التحقق من تغطية الطرق…"],
  disabled: [
    "Routing is optional. Ask your administrator to enable the local routing service for this workspace. You can still plan the trip manually.",
    "تقدير المسار اختياري. اطلب من المسؤول تفعيل خدمة المسارات المحلية لمساحة العمل هذه. يمكنك مواصلة التخطيط يدويًا.",
  ],
  retry: ["Check again", "إعادة التحقق"],
  open: ["Enter stops", "إدخال المحطات"],
  close: ["Close and clear", "إغلاق ومسح"],
  scope: [
    "Use only authorized stops for this trip. The server checks dispatch access for the trip and vehicle and verifies regional coverage.",
    "أدخل المحطات المصرح بها لهذه الرحلة فقط. يتحقق الخادم من صلاحية تنسيق الرحلة والمركبة ومن التغطية الإقليمية.",
  ],
  privacy: [
    "Estimate sends the coordinates to the workspace routing service in the order shown. Closing clears the fields. This preview does not save a route, schedule a vehicle or change readiness.",
    "عند طلب التقدير تُرسل الإحداثيات إلى خدمة المسارات لمساحة العمل بالترتيب الظاهر. تُمسح الحقول عند الإغلاق. لا تحفظ المعاينة المسار ولا تجدول مركبة ولا تغيّر الجاهزية.",
  ],
  limits: [
    "Enter 2–20 stops in decimal degrees, up to eight decimal places. Latitude runs from −90 to 90 and longitude from −180 to 180.",
    "أدخل من محطتين إلى ٢٠ محطة بالدرجات العشرية حتى ثماني منازل. يتراوح خط العرض من ‎−٩٠ إلى ٩٠ وخط الطول من ‎−١٨٠ إلى ١٨٠.",
  ],
  ready: [
    "Select a ready vehicle within your dispatch scope.",
    "اختر مركبة جاهزة ضمن نطاق صلاحيتك للتنسيق.",
  ],
  scheduled: [
    "This estimate uses the vehicle already scheduled for this trip.",
    "يستخدم التقدير المركبة المجدولة لهذه الرحلة.",
  ],
  stop: ["Stop", "المحطة"],
  latitude: ["Latitude", "خط العرض"],
  longitude: ["Longitude", "خط الطول"],
  add: ["Add stop", "إضافة محطة"],
  remove: ["Remove stop", "حذف المحطة"],
  estimate: ["Estimate in this order", "تقدير المسار بهذا الترتيب"],
  loading: [
    "Checking access and estimating…",
    "جارٍ التحقق من الصلاحية وحساب التقدير…",
  ],
  stale: [
    "The trip or vehicle changed, or access is unavailable. Reopen the current record and check dispatch permission.",
    "تغيّرت الرحلة أو المركبة أو تعذّر الوصول. أعد فتح السجل الحالي وتحقق من صلاحية التنسيق.",
  ],
  "invalid-stops": [
    "Check each coordinate and the number of stops.",
    "تحقق من إحداثيات كل محطة وعدد المحطات.",
  ],
  "no-route": [
    "No connected driving route was found. Check coverage and whether every stop is within 100 metres of a routable road.",
    "تعذّر العثور على مسار قيادة متصل. تحقّق من التغطية ووجود طريق متاح على بُعد ١٠٠ متر أو أقل من كل محطة.",
  ],
  limitsResult: [
    "Estimated driving only. Stops keep their entered order. Allow for conditions, closures, vehicle restrictions and time at stops.",
    "تقدير للقيادة فقط مع الحفاظ على ترتيب المحطات المدخل. راعِ حالة الطريق والإغلاقات وقيود المركبة ومدة التوقف.",
  ],
  distance: ["Distance (metres)", "المسافة (متر)"],
  duration: ["Driving time (minutes)", "مدة القيادة (دقيقة)"],
  dataset: ["Road dataset revision", "نسخة بيانات الطرق"],
  contributors: ["© OpenStreetMap contributors", "© مساهمو OpenStreetMap"],
  license: ["ODbL 1.0", "ODbL 1.0"],
  credit: ["Map data credit", "نسبة بيانات الخريطة"],
} as const;

export function useRouteCopy() {
  const { i18n } = useTranslation("fleet");
  const locale = i18n.language.startsWith("ar") ? 1 : 0;
  return (key: keyof typeof labels) => labels[key][locale];
}
