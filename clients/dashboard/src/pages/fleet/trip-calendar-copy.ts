import { useTranslation } from "react-i18next";

const copy = {
  title: ["Booking calendar", "تقويم الحجوزات"],
  from: ["Start date (UTC)", "تاريخ البداية (UTC)"],
  through: ["End date (UTC)", "تاريخ النهاية (UTC)"],
  range: ["Choose up to 31 calendar days. The end date is included.", "اختر فترة لا تتجاوز 31 يومًا وتشمل تاريخ النهاية."],
  empty: ["No scheduled or active bookings are visible for these dates.", "لا تظهر حجوزات مجدولة أو جارية في هذه الفترة."],
  unavailable: ["The result is unavailable. Check the selected dates, your access and the connection.", "النتيجة غير متاحة. تحقّق من التواريخ والصلاحيات والاتصال."],
  scheduled: ["Scheduled", "مجدولة"],
  active: ["In progress", "جارية"],
  availability: ["Booking availability", "توفر الموارد للحجز"],
  subject: ["Check availability for", "المورد المطلوب التحقق من توفره"],
  start: ["Check from (UTC)", "التحقق من وقت البداية (UTC)"],
  end: ["Check until (UTC)", "التحقق حتى وقت النهاية (UTC)"],
  interval: ["Use an increasing interval of up to 31 days.", "اختر وقت نهاية يلي البداية ضمن فترة لا تتجاوز 31 يومًا."],
  vehicle: ["Vehicle", "مركبة"],
  driver: ["Driver", "سائق"],
  check: ["Check interval", "التحقق من الفترة"],
  busy: ["An existing booking overlaps this interval.", "يتداخل حجز قائم مع هذه الفترة."],
  free: ["No booking overlaps this interval. Scheduling still checks readiness and current availability.", "لا يوجد حجز متداخل في هذه الفترة. تتحقق الجدولة من الجاهزية والتوفر عند الحفظ."],
} as const;

export function useTripCalendarCopy() {
  const { i18n } = useTranslation("fleet");
  return (key: keyof typeof copy) => copy[key][i18n.language.startsWith("ar") ? 1 : 0];
}
