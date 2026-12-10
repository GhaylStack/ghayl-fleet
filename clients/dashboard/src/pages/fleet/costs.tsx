import { useQuery } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { Download } from "lucide-react";
import { fleetCostSummary, type FleetRecord } from "@/api/fleet";
import { Button } from "@/components/ui/button";
import { useAuth } from "@/auth/use-auth";
import { DepreciationPanel } from "./depreciation-panel";
import { useFleet } from "./context";
import { useFleetFormat } from "./hooks";
import { FleetError, FleetLoading, FleetSection, FleetTable, Metric } from "./ui";
import { csvCell, downloadFile } from "./csv";
import { fleetKey } from "./model";

export function FleetCosts({ from, to, vehicleId }: { from: string; to: string; vehicleId?: string }) {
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
  const exportCosts = () => {
    // Keep positional consumers of the original nine columns compatible.
    const keys = ["code", "registration", "currency", "distanceKm", "fuelCost",
      "maintenanceCost", "additionalExpenseCost", "totalCost", "costPerKm"] as const;
    const header = keys.map(key =>
      t(fleetKey(`field.${key}`), { unit: "km" }) + (key === "distanceKm" ? " (km)" : ""));
    if (showCharging) header.push(t("field.chargingEnergyKwh"), t("field.chargingCost"), t("reports.from"), t("reports.to"));
    const rows = data.vehicles.map(row => [
      ...keys.map(key => key === "currency" ? data.currency : row[key]),
      ...(showCharging ? [row.chargingEnergyKwh, row.chargingCost, data.from, data.to] : []),
    ]);
    const lines = [header, ...rows].map(row => row.map(csvCell).join(","));
    downloadFile(new Blob(["\uFEFF", lines.join("\r\n")], { type: "text/csv;charset=utf-8" }),
      `fleet-costs-${data.from}-${data.to}.csv`);
  };
  const categories = [
    { category: "fuel", amount: data.fuelCost },
    ...(showCharging ? [{ category: "charging", amount: data.chargingCost }] : []),
    { category: "maintenance", amount: data.maintenanceCost },
    ...data.categories,
  ];
  return <FleetSection title={t("costs.title")}>
    <p className="mb-4 text-sm leading-relaxed text-[var(--color-muted-foreground)]">{t("costs.description")}</p>
    <div className={`grid grid-cols-1 gap-3 ${showCharging ? "sm:grid-cols-2 xl:grid-cols-4" : "sm:grid-cols-3"}`}>
      <Metric title={t("field.totalCost")} value={<span className="text-xl">{format.money(data.totalCost, data.currency)}</span>} />
      <Metric title={t("field.additionalExpenseCost")} value={<span className="text-xl">{format.money(data.additionalExpenseCost, data.currency)}</span>} />
      <Metric title={t("field.costPerDistance", { unit })} value={<span className="text-xl">{rate(data.costPerKm)}</span>} />
      {showCharging && <Metric title={t("field.chargingEnergyKwh")}
        value={<span className="text-xl">{energy(data.chargingEnergyKwh)}</span>} />}
    </div>
    <p className="mt-3 text-xs leading-relaxed text-[var(--color-muted-foreground)]">{t("costs.method")}{showCharging && ` ${t("costs.chargingMethod")}`}</p>
    <div className="mt-5 grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
      {categories.map(({ category, amount }) => <div key={category} className="rounded-lg border border-[var(--color-border)] p-3">
        <div className="flex items-center justify-between gap-3 text-sm"><span>{t(fleetKey(`expenseCategory.${category}`))}</span><bdi className="font-medium">{money(amount)}</bdi></div>
        {amount != null && <div className="mt-2 h-1.5 overflow-hidden rounded-full bg-[var(--color-muted)]" aria-hidden><div className="h-full rounded-full bg-[var(--color-primary)]" style={{ width: `${data.totalCost > 0 ? Math.min(100, amount / data.totalCost * 100) : 0}%` }} /></div>}
      </div>)}
    </div>
    <div className="my-4 flex justify-end"><Button size="sm" variant="outline" disabled={!data.vehicles.length} onClick={exportCosts}><Download className="size-4" />{t("costs.export")}</Button></div>
    <FleetTable caption={t("costs.vehicleTotals")} rows={data.vehicles.map(row => ({
      ...row,
      id: row.vehicleId,
      fuelCost: money(row.fuelCost),
      chargingEnergyKwh: energy(row.chargingEnergyKwh),
      chargingCost: money(row.chargingCost),
      additionalExpenseCost: money(row.additionalExpenseCost),
      totalCost: money(row.totalCost),
      costPerDistance: rate(row.costPerKm),
    })) as FleetRecord[]}
      columns={[{ name: "vehicleId", type: "vehicle" }, { name: "fuelCost" },
        ...(showCharging ? [{ name: "chargingEnergyKwh" }, { name: "chargingCost" }] : []),
        { name: "additionalExpenseCost" }, { name: "totalCost" }, { name: "costPerDistance" }]} />
    <DepreciationPanel key={JSON.stringify([...scope, data.currency])} data={data} />
  </FleetSection>;
}
