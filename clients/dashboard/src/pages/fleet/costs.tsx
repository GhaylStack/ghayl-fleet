import { useState } from "react";
import { apiFetch } from "@/lib/api-client";
import { Button } from "@/components/ui/button";
import { useQuery } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { fleetCostSummary, type FleetCostSummary, type FleetRecord } from "@/api/fleet";
import { useAuth } from "@/auth/use-auth";
import { DepreciationPanel } from "./depreciation-panel";
import { useFleet } from "./context";
import { useFleetFormat } from "./hooks";
import { FleetError, FleetLoading, FleetSection, FleetTable, Metric } from "./ui";
import { fleetKey } from "./model";
import { matchVehicles } from "./cost-pairs";
import { VehicleChanges } from "./vehicle-changes";
import { FleetReportExport } from "./report-export";

export function FleetCosts({ from, to, vehicleId, exportDisabled }: { from: string; to: string; vehicleId?: string; exportDisabled: boolean }) {
  const { tenant, settings } = useFleet();
  const { t } = useTranslation("fleet");
  const format = useFleetFormat();
  const { user, impersonation } = useAuth();
  const scope = [tenant, user?.id, impersonation?.actorUserId, from, to, vehicleId];
  const query = useQuery({
    queryKey: ["fleet", tenant, "cost-summary", { from, to, vehicleId }, user?.id, impersonation?.actorUserId],
    queryFn: () => fleetCostSummary(from, to, vehicleId),
  });
  if (query.isPending) return <FleetLoading />;
  if (query.isError) return <FleetError error={query.error} retry={() => void query.refetch()} />;
  const data = query.data;
  const showCharging = data.chargingEnergyKwh != null || data.chargingCost != null ||
    data.vehicles.some(row => row.chargingEnergyKwh != null || row.chargingCost != null);
  const unavailable = t("costs.unavailable");
  const energy = (value?: number) => value == null ? unavailable : format.number(value, 3);
  const money = (value?: number) => value == null ? unavailable : format.money(value, data.currency);
  const unit = t(fleetKey(`unit.${settings.distanceUnit}`));
  const rate = (costPerKm: number | null) => costPerKm === null ? t("costs.noDistance") :
    format.money(costPerKm * (settings.distanceUnit === "mi" ? 1.609344 : 1), data.currency);
  const categories = [
    { category: "fuel", amount: data.fuelCost },
    ...(showCharging ? [{ category: "charging", amount: data.chargingCost }] : []),
    { category: "maintenance", amount: data.maintenanceCost },
    ...data.categories,
  ];
  const reportKey = JSON.stringify([...scope, data.currency]);
  return <FleetSection title={t("costs.title")}>
    <p className="mb-4 text-sm leading-relaxed text-[var(--color-muted-foreground)]">{t("costs.description")}</p>
    <div className={`grid grid-cols-1 gap-3 ${showCharging ? "sm:grid-cols-2 xl:grid-cols-4" : "sm:grid-cols-3"}`}>
      <Metric title={t("field.totalCost")} value={<span className="text-xl">{format.money(data.totalCost, data.currency)}</span>} />
      <Metric title={t("field.additionalExpenseCost")} value={<span className="text-xl">{format.money(data.additionalExpenseCost, data.currency)}</span>} />
      <Metric title={t("field.costPerDistance", { unit })} value={<span className="text-xl">{rate(data.costPerKm)}</span>} />
      {showCharging && <Metric title={t("field.chargingEnergyKwh")}
        value={<span className="text-xl">{energy(data.chargingEnergyKwh)}</span>} />}
    </div>
    {!exportDisabled && !query.isFetching && <DistanceReview key={"distance:" + reportKey} data={data} />}
    <CostComparison key={"comparison:" + reportKey} current={data} vehicleId={vehicleId} disabled={exportDisabled || query.isFetching} />
    <p className="mt-3 text-xs leading-relaxed text-[var(--color-muted-foreground)]">{t("costs.method")}{showCharging && ` ${t("costs.chargingMethod")}`}</p>
    <div className="mt-5 grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
      {categories.map(({ category, amount }) => <div key={category} className="rounded-lg border border-[var(--color-border)] p-3">
        <div className="flex items-center justify-between gap-3 text-sm"><span>{t(fleetKey(`expenseCategory.${category}`))}</span><bdi className="font-medium">{money(amount)}</bdi></div>
        {amount != null && <div className="mt-2 h-1.5 overflow-hidden rounded-full bg-[var(--color-muted)]" aria-hidden><div className="h-full rounded-full bg-[var(--color-primary)]" style={{ width: `${data.totalCost > 0 ? Math.min(100, amount / data.totalCost * 100) : 0}%` }} /></div>}
      </div>)}
    </div>
    <div className="my-4 flex justify-end">
      <FleetReportExport id="fleet-costs" from={data.from} to={data.to} vehicleId={vehicleId}
        disabled={exportDisabled || query.isFetching || !data.vehicles.length} />
    </div>
    <FleetTable caption={t("costs.vehicleTotals")} rows={data.vehicles.map(row => ({
      ...row,
      id: row.vehicleId,
      fuelCost: money(row.fuelCost),
      maintenanceCost: money(row.maintenanceCost),
      chargingEnergyKwh: energy(row.chargingEnergyKwh),
      chargingCost: money(row.chargingCost),
      additionalExpenseCost: money(row.additionalExpenseCost),
      totalCost: money(row.totalCost),
      costPerDistance: rate(row.costPerKm),
    })) as FleetRecord[]}
      columns={[{ name: "vehicleId", type: "vehicle" }, { name: "fuelCost" }, { name: "maintenanceCost" },
        ...(showCharging ? [{ name: "chargingEnergyKwh" }, { name: "chargingCost" }] : []),
        { name: "additionalExpenseCost" }, { name: "totalCost" }, { name: "costPerDistance" }]} />
    {data.vehicles.length > 0 && !impersonation && !exportDisabled && <SourcePanel key={"sources:" + reportKey} data={data} />}
    <DepreciationPanel key={reportKey} data={data} />
  </FleetSection>;
}

// Surface the vehicles whose spending contributes to the numerator only.
// Keep the server's fleet totals and rate intact, including for parked vehicles.
function DistanceReview({ data }: { data: FleetCostSummary }) {
  const { t } = useTranslation("fleet");
  const fmt = useFleetFormat();
  const rows = data.vehicles.filter(row => row.totalCost > 0 && row.distanceKm === 0);
  if (!rows.length) return null;
  const total = rows.reduce((sum, row) => sum + row.totalCost, 0);
  return (
    <details className="mt-4 rounded-lg border border-[var(--color-border)] p-3 text-sm">
      <summary className="cursor-pointer break-words py-2 font-semibold">
        {t("costs.reviewDistance")} ({fmt.number(rows.length)}) · <bdi>{fmt.money(total, data.currency)}</bdi>
      </summary>
      <p className="my-2 text-[var(--color-muted-foreground)]">{t("costs.distanceExplanation")}</p>
      <ul className="divide-y divide-[var(--color-border)]" aria-label={t("costs.reviewDistance")}>
        {rows.map(row => (
          <li className="flex flex-wrap items-center justify-between gap-2 py-3" key={row.vehicleId}>
            <div className="min-w-0">
              <p className="break-words font-medium"><bdi>{row.code}</bdi> · <bdi>{row.registration}</bdi></p>
              <p className="text-[var(--color-muted-foreground)]">
                {row.completedTrips ? t("costs.reviewReadings") : t("costs.noCompletedTrips")}
              </p>
            </div>
            <bdi className="tabular-nums">{fmt.money(row.totalCost, data.currency)}</bdi>
          </li>
        ))}
      </ul>
    </details>
  );
}

// ISO dates identify workspace calendar days. UTC arithmetic avoids losing or
// gaining a day when the browser and workspace observe different DST rules.
function precedingPeriod(from: string, to: string) {
  const day = 86_400_000;
  const start = Date.parse(from + "T00:00:00Z");
  const end = Date.parse(to + "T00:00:00Z");
  if (!Number.isFinite(start) || !Number.isFinite(end) || end < start || end - start > 366 * day) return null;
  const previous = new Date(start - (end - start + day));
  if (previous.getUTCFullYear() < 1900) return null;
  return { from: previous.toISOString().slice(0, 10), to: new Date(start - day).toISOString().slice(0, 10) };
}

function CostComparison({ current, vehicleId, disabled }: {
  current: FleetCostSummary;
  vehicleId?: string;
  disabled: boolean;
}) {
  const { t, i18n } = useTranslation("fleet");
  const local = (en: string, ar: string) => i18n.language.startsWith("ar") ? ar : en;
  const { tenant, settings } = useFleet();
  const { user, impersonation } = useAuth();
  const fmt = useFleetFormat();
  const [expanded, setExpanded] = useState(false);
  const period = precedingPeriod(current.from, current.to);
  const visible = expanded && !disabled;
  const comparison = useQuery({
    queryKey: ["fleet", tenant, "cost-summary", { ...period, vehicleId }, user?.id, impersonation?.actorUserId],
    queryFn: () => fleetCostSummary(period!.from, period!.to, vehicleId),
    enabled: visible && !!period,
    staleTime: 0,
  });
  if (!period || !current.vehicles.length) return null;

  const previous = comparison.data;
  const pairs = previous && previous.currency === current.currency && previous.from === period.from &&
    previous.to === period.to ? matchVehicles(previous.vehicles, current.vehicles) : null;
  const money = (value: number) => fmt.money(value, current.currency);
  const unit = t(fleetKey(`unit.${settings.distanceUnit}`));
  const rate = (value: number) => money(value * (settings.distanceUnit === "mi" ? 1.609344 : 1));
  const used = (data: FleetCostSummary) => data.vehicles.filter(v => v.completedTrips > 0).length;
  const measures: [string, (data: FleetCostSummary) => number | null | undefined, (value: number) => string][] = [
    [t("field.totalCost"), data => data.totalCost, money],
    [t("field.fuelCost"), data => data.fuelCost, money],
    [t("field.chargingCost"), data => data.chargingCost, money],
    [t("field.maintenanceCost"), data => data.maintenanceCost, money],
    [t("field.additionalExpenseCost"), data => data.additionalExpenseCost, money],
    [t("field.costPerDistance", { unit }), data => data.costPerKm, rate],
    [t("metric.completedTrips"), data => data.completedTrips, fmt.number],
    [t("metric.distanceKm"), data => data.distanceKm, fmt.distance],
    [t("field.chargingEnergyKwh"), data => data.chargingEnergyKwh, value => fmt.number(value, 3)],
    [local("Vehicles used", "المركبات المستخدمة"), used, fmt.number],
  ];
  const unavailable = t("costs.unavailable");
  const title = local("Compare with the previous period", "المقارنة بالفترة السابقة");
  const columns = [
    local("Measure", "المؤشر"),
    fmt.date(period.from) + " – " + fmt.date(period.to),
    fmt.date(current.from) + " – " + fmt.date(current.to),
    local("Change", "التغيّر"),
  ];
  return <div className="mt-4 space-y-3">
    <Button type="button" variant="outline" className="h-auto min-h-10 max-w-full whitespace-normal"
      aria-expanded={visible} disabled={disabled} onClick={() => setExpanded(!expanded)}>
      {visible ? local("Hide comparison", "إخفاء المقارنة") : title}
    </Button>
    {visible && (comparison.isError
      ? <FleetError error={comparison.error} retry={() => void comparison.refetch()} />
      : comparison.isFetching || !previous ? <FleetLoading />
      : !pairs ? <p role="status">{local(
        "The visible vehicles, dates or currency changed. Refresh both periods before comparing.",
        "تغيّرت المركبات المتاحة أو التواريخ أو العملة. حدّث الفترتين قبل المقارنة.")}</p>
      : <>
        <p className="text-sm text-[var(--color-muted-foreground)]">{local(
          "Equal calendar periods in the workspace time zone. Vehicles used counts vehicles with a completed trip out of",
          "فترتان متساويتان وفق توقيت مساحة العمل. عدد المركبات المستخدمة يحسب المركبات التي أكملت رحلة من أصل")}{" "}
          {fmt.number(current.vehicles.length)}. {local(
          "This indicates recorded use, not available operating hours. Exports cover the selected period.",
          "يقيس المؤشر الاستخدام المسجّل دون تقدير ساعات التشغيل المتاحة. يقتصر التصدير على الفترة المختارة.")}</p>
        <VehicleChanges pairs={pairs} currency={current.currency} />
        <div className="fleet-table-wrap" role="region" aria-label={title}>
          <table className="fleet-table">
            <caption className="sr-only">{title}</caption>
            <thead><tr>{columns.map(column => <th scope="col" key={column}>{column}</th>)}</tr></thead>
            <tbody>{measures.map(([label, read, format]) => {
              const a = read(previous);
              const b = read(current);
              const delta = a == null || b == null ? null : Number((b - a).toFixed(3));
              return <tr key={label}>
                <td data-label={columns[0]}>{label}</td>
                <td data-label={columns[1]}><bdi>{a == null ? unavailable : format(a)}</bdi></td>
                <td data-label={columns[2]}><bdi>{b == null ? unavailable : format(b)}</bdi></td>
                <td data-label={columns[3]}><bdi>{delta == null ? unavailable :
                  (delta > 0 ? "+" : delta < 0 ? "−" : "") + format(Math.abs(delta))}</bdi></td>
              </tr>;
            })}</tbody>
          </table>
        </div>
      </>)}
  </div>;
}

type CostSource = "fuel" | "maintenance" | "charging" | "expenses";
type CostSourcePage = {
  items: { id: string; occurredOnUtc?: string; incurredOn?: string; currency: string; amount: number;
    litres?: number; energyKwh?: number; category?: string }[];
  hasMore: boolean;
};

function SourcePanel({ data }: { data: FleetCostSummary }) {
  const { tenant } = useFleet();
  const { user, impersonation } = useAuth();
  const { t, i18n } = useTranslation("fleet");
  const local = (en: string, ar: string) => i18n.language.startsWith("ar") ? ar : en;
  const fmt = useFleetFormat();
  const [open, setOpen] = useState(false);
  const [vehicleId, setVehicleId] = useState(data.vehicles.length === 1 ? data.vehicles[0].vehicleId : "");
  const [source, setSource] = useState<CostSource>("fuel");
  const [page, setPage] = useState(1);
  const vehicle = data.vehicles.find(row => row.vehicleId === vehicleId);
  const payload = { from: data.from, to: data.to, vehicleId, source, page };
  const records = useQuery({
    queryKey: ["fleet", tenant, "cost-sources", payload, user?.id, impersonation?.actorUserId],
    queryFn: ({ signal }) => apiFetch<CostSourcePage>("/api/v1/fleet/cost-summary/sources", {
      method: "POST", body: JSON.stringify(payload), cache: "no-store", signal,
    }),
    enabled: open && !!vehicle,
    gcTime: 0,
    staleTime: 0,
    retry: false,
  });
  const titles = {
    fuel: t("field.fuelCost"), charging: t("field.chargingCost"),
    maintenance: t("field.maintenanceCost"), expenses: t("field.additionalExpenseCost"),
  };
  const total = vehicle && {
    fuel: vehicle.fuelCost, charging: vehicle.chargingCost,
    maintenance: vehicle.maintenanceCost, expenses: vehicle.additionalExpenseCost,
  }[source];
  const title = local("View source records", "عرض السجلات المصدرية");
  return <div className="my-4 space-y-3">
    <Button type="button" variant="outline" aria-expanded={open} onClick={() => setOpen(!open)}>
      {open ? local("Close source records", "إغلاق السجلات المصدرية") : title}
    </Button>
    {open && <>
      <div className="grid gap-3 sm:grid-cols-2">
        <label className="min-w-0 text-sm">{t("field.vehicleId")}
          <select className="fleet-input mt-1" value={vehicle?.vehicleId ?? ""} onChange={e => {
            setVehicleId(e.currentTarget.value); setPage(1);
          }}>
            <option value="">{local("Choose a vehicle", "اختر مركبة")}</option>
            {data.vehicles.map(row => <option key={row.vehicleId} value={row.vehicleId}>{row.code} · {row.registration}</option>)}
          </select>
        </label>
        <label className="min-w-0 text-sm">{local("Cost source", "مصدر التكلفة")}
          <select className="fleet-input mt-1" value={source} onChange={e => {
            setSource(e.currentTarget.value as CostSource); setPage(1);
          }}>
            {Object.entries(titles).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
          </select>
        </label>
      </div>
      <p className="text-sm text-[var(--color-muted-foreground)]">{local(
        "Source records follow current owner permissions. A temporary assignment alone does not grant access.",
        "تتبع السجلات المصدرية صلاحيات المالك الحالي. لا يكفي التخصيص المؤقت وحده للوصول.")}</p>
      {vehicle && <>
        <p className="font-medium">{titles[source]} · <bdi>{fmt.date(data.from)} – {fmt.date(data.to)}</bdi> ·{" "}
          <bdi>{total == null ? t("costs.unavailable") : fmt.money(total, data.currency)}</bdi></p>
        {records.isError ? <FleetError error={records.error} retry={() => void records.refetch()} />
          : records.isFetching || !records.data ? <FleetLoading />
          : <>
            {!records.data.items.length && <p role="status">{local("No entries for these filters.", "لا توجد سجلات مطابقة لهذه المرشحات.")}</p>}
            <ul aria-label={title} className="divide-y divide-[var(--color-border)]">
              {records.data.items.map(row => <li key={row.id} className="flex flex-wrap items-center justify-between gap-2 py-3 text-sm">
                <div className="min-w-0">
                  <p><bdi>{row.occurredOnUtc ? fmt.date(row.occurredOnUtc, true) : fmt.date(row.incurredOn)}</bdi></p>
                  <bdi className="break-all text-xs text-[var(--color-muted-foreground)]">{row.id}</bdi>
                </div>
                {row.category && <span>{t(fleetKey(`expenseCategory.${row.category}`))}</span>}
                {row.litres != null && <bdi>{fmt.volume(row.litres)}</bdi>}
                {row.energyKwh != null && <bdi>{fmt.number(row.energyKwh, 3)} {local("kWh", "ك.و.س")}</bdi>}
                <bdi className="font-medium tabular-nums">{fmt.money(row.amount, row.currency)}</bdi>
              </li>)}
            </ul>
            {(page > 1 || records.data.hasMore) && <div className="flex items-center gap-2">
              <Button type="button" variant="outline" disabled={page === 1} onClick={() => setPage(page - 1)}>{t("common.previous")}</Button>
              <span role="status">{fmt.number(page)}</span>
              <Button type="button" variant="outline" disabled={!records.data.hasMore} onClick={() => setPage(page + 1)}>{t("common.next")}</Button>
            </div>}
          </>}
      </>}
    </>}
  </div>;
}
