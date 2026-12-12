import { useTranslation } from "react-i18next";
import { useFleet } from "./context";

export function FuelCardTime({ value }: { value: string }) {
  const { i18n } = useTranslation();
  const { settings } = useFleet();
  const time = new Date(value);
  if (!Number.isFinite(time.getTime())) return <bdi dir="ltr">{value}</bdi>;
  const stamp = new Intl.DateTimeFormat(i18n.language, {
    numberingSystem: "latn",
    timeZone: settings.timeZone,
    dateStyle: "medium",
    timeStyle: "medium",
  }).format(time);
  return <time dateTime={value} title={value} className="flex flex-wrap items-baseline gap-x-2 tabular-nums">
    <bdi dir={i18n.dir()}>{stamp}</bdi>
    <bdi dir="ltr" className="text-xs text-muted-foreground">{settings.timeZone}</bdi>
  </time>;
}
