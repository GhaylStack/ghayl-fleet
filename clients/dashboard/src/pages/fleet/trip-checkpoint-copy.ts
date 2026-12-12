import { useTranslation } from "react-i18next";

const labels = {
  field: ["Trip checkpoint", "نقطة تسجيل الرحلة"],
  offline: ["Offline. Save the reading in this tab. Reconnect and confirm to update the trip.", "أنت غير متصل. احفظ القراءة في علامة التبويب هذه ثم اتصل وأكّد لتحديث الرحلة."],
  save: ["Save reading in tab", "حفظ القراءة في التبويب"],
  replace: ["Replace saved reading", "استبدال القراءة المحفوظة"],
  restore: ["Use saved reading", "استخدام القراءة المحفوظة"],
  discard: ["Discard draft", "حذف المسوّدة"],
  stored: ["Draft saved in this tab", "مسوّدة محفوظة في هذا التبويب"],
  scope: ["Only the odometer is saved for up to 24 hours in this tab. Notes and location stay out of the draft. The server records the time of confirmation.", "يمكن استخدام قراءة العدّاد المحفوظة في هذا التبويب لمدة 24 ساعة. لا تشمل المسوّدة الملاحظات أو الموقع. يسجّل الخادم وقت التأكيد."],
  stale: ["The draft expired or the trip, vehicle or unit changed. Discard it and check the current reading.", "انتهت صلاحية المسوّدة أو تغيّرت الرحلة أو المركبة أو الوحدة. احذف المسوّدة وراجع القراءة الحالية."],
  blocked: ["This browser could not save or read the draft. Keep the reading separately.", "تعذّر حفظ المسوّدة أو قراءتها في هذا المتصفح. احتفظ بالقراءة بشكل منفصل."],
  check: ["Check the reading, then confirm online. Reconnecting never submits it automatically.", "راجع القراءة ثم أكّد عند الاتصال. لن تُرسل القراءة تلقائيًا عند عودة الاتصال."],
  distance: ["Distance since departure", "المسافة منذ الانطلاق"],
  lower: ["The reading is below the departure odometer.", "القراءة أقل من قراءة العدّاد عند الانطلاق."],
  locate: ["Get location once", "تحديد الموقع مرة واحدة"],
  privacy: ["Optional. Use while parked with permission. Fleet only displays this device reading here. Copying places it on your clipboard.", "اختياري. استخدمه بإذن أثناء التوقف. يعرض فليت قراءة الجهاز هنا فقط. عند النسخ تُنقل القراءة إلى الحافظة."],
  locating: ["Getting location…", "جارٍ تحديد الموقع…"],
  denied: ["Location permission was denied. Continue with the odometer or allow access in browser settings.", "رُفض إذن الموقع. يمكنك المتابعة بالعدّاد أو السماح بالموقع في إعدادات المتصفح."],
  unavailable: ["Location unavailable. Check HTTPS and device location settings. You can still submit the reading.", "الموقع غير متاح. تحقّق من اتصال HTTPS وإعدادات الموقع. يمكنك إرسال قراءة العدّاد."],
  accuracy: ["Reported accuracy (m)", "الدقة المعلنة بالمتر"],
  clear: ["Clear location", "مسح الموقع"],
  copy: ["Copy checkpoint", "نسخ نقطة التسجيل"],
  copied: ["Checkpoint copied", "نُسخت نقطة التسجيل"],
  failed: ["Clipboard unavailable. Select the coordinates to copy manually.", "الحافظة غير متاحة. حدّد الإحداثيات للنسخ يدويًا."],
} as const;

export function useCheckpointCopy() {
  const { i18n } = useTranslation("fleet");
  return (key: keyof typeof labels) => labels[key][i18n.language.startsWith("ar") ? 1 : 0];
}
