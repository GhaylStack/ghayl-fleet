import { useTranslation } from "react-i18next";
import { ApiRequestError } from "@/lib/api-client";
import { fleetKey, fromCanonical } from "./model";
import { useFleet } from "./context";
export function useFleetError() {
  const { t } = useTranslation("fleet");
  return (error: unknown) => {
    if (error instanceof ApiRequestError) {
      if (error.problem?.code?.startsWith("Fleet.") && error.problem.detail)
        return error.problem.detail;
      if (error.status === 409) return t("common.conflict");
      if (error.status === 403) return t("common.forbidden");
      if (error.status === 404) return t("common.notFound");
      if (error.status === 400) return t("common.validation");
    }
    return t("common.networkError");
  };
}
export function useFleetFormat() {
  const { settings } = useFleet();
  const { i18n, t } = useTranslation("fleet");
  const number = (value: number, maximumFractionDigits = 1) =>
    new Intl.NumberFormat(i18n.language, {
      numberingSystem: "latn",
      maximumFractionDigits,
    }).format(value);
  const money = (value: number, currency = settings.currency) =>
    new Intl.NumberFormat(i18n.language, {
      style: "currency",
      currency,
      numberingSystem: "latn",
      maximumFractionDigits: 3,
    }).format(value);
  const date = (value: unknown, time = false) => {
    if (typeof value !== "string" || !value) return t("common.none");
    const parsed = new Date(time ? value : `${value.slice(0, 10)}T12:00:00Z`);
    if (Number.isNaN(parsed.getTime())) return t("common.none");
    return new Intl.DateTimeFormat(i18n.language, {
      numberingSystem: "latn",
      timeZone: time ? settings.timeZone : "UTC",
      dateStyle: "medium",
      ...(time ? { timeStyle: "short" as const } : {}),
    }).format(parsed);
  };
  const distance = (value: number) =>
    `${number(fromCanonical(value, "odometerKm", settings))} ${t(fleetKey(`unit.${settings.distanceUnit}`))}`;
  const volume = (value: number) =>
    `${number(fromCanonical(value, "litres", settings))} ${t(fleetKey(`unit.${settings.volumeUnit}`))}`;
  return { number, money, date, distance, volume };
}
