import type { VehicleTotalCost } from "@/api/fleet";
import { useState } from "react";
import { useTranslation } from "react-i18next";
import { difference, type matchVehicles } from "./cost-pairs";
import { Button } from "@/components/ui/button";
import { useFleetFormat } from "./hooks";

const fields = ["fuelCost", "chargingCost", "maintenanceCost", "additionalExpenseCost"] as const;

export function VehicleChanges({ pairs, currency }: {
  pairs: NonNullable<ReturnType<typeof matchVehicles<VehicleTotalCost>>>;
  currency: string;
}) {
  const { t } = useTranslation("fleet");
  const fmt = useFleetFormat();
  const [filter, setFilter] = useState("");
  const [limit, setLimit] = useState(5);
  const rows = pairs.filter(({ change }) => filter === "up" ? change > 0 :
    filter === "down" ? change < 0 : filter === "same" ? change === 0 : true);
  const money = (value?: number) => value == null ? t("costs.unavailable") : fmt.money(value, currency);
  const delta = (amount: number) => (amount > 0 ? "+" : amount < 0 ? "−" : "") + money(Math.abs(amount));
  const title = t("costs.vehicleChange");
  const labels = [t("costs.earlier"), t("costs.applied"), t("costs.difference")];
  return <section aria-label={title} className="grid min-w-0 gap-3 rounded-lg border border-[var(--color-border)] p-3 text-sm">
    <div className="flex flex-wrap items-center justify-between gap-3">
      <div>
        <h3 className="font-semibold">{title}</h3>
        <p className="text-[var(--color-muted-foreground)]">{t("costs.vehicleHelp")}</p>
      </div>
      <label className="min-w-0">{t("costs.movement")}
        <select className="fleet-input mt-1" value={filter} onChange={e => { setFilter(e.target.value); setLimit(5); }}>
          <option value="">{t("costs.allVehicles")}</option>
          <option value="up">{t("costs.increases")}</option>
          <option value="down">{t("costs.decreases")}</option>
          <option value="same">{t("costs.stable")}</option>
        </select>
      </label>
    </div>
    <p role="status">{rows.length ? <>{t("costs.movement")} · <bdi>{fmt.number(Math.min(limit, rows.length))} / {fmt.number(rows.length)}</bdi></>
      : t("costs.noMatch")}</p>
    {rows.slice(0, limit).map(({ row, before, change }) =>
      <details key={row.vehicleId} className="min-w-0 border-t border-[var(--color-border)] pt-1">
        <summary className="cursor-pointer break-words py-2">
          <bdi className="font-semibold">{row.code}</bdi> · <bdi>{row.registration}</bdi> · <bdi dir="ltr">{delta(change)}</bdi>
        </summary>
        <div className="fleet-table-wrap">
          <table className="fleet-table">
            <caption className="sr-only">{title} · {row.code} · {row.registration}</caption>
            <thead><tr><th scope="col">{t("costs.title")}</th>
              {labels.map(label => <th scope="col" key={label}>{label}</th>)}</tr></thead>
            <tbody>{[...fields, "totalCost" as const].map(field => {
              const a = before[field];
              const b = row[field];
              return <tr key={field}>
                <td>{t(`field.${field}` as const)}</td>
                <td data-label={labels[0]}><bdi>{money(a)}</bdi></td>
                <td data-label={labels[1]}><bdi>{money(b)}</bdi></td>
                <td data-label={labels[2]}><bdi dir="ltr">{a == null || b == null ? t("costs.unavailable") : delta(difference(b, a))}</bdi></td>
              </tr>;
            })}</tbody>
          </table>
        </div>
      </details>)}
    {limit < rows.length && <Button type="button" variant="outline" onClick={() => setLimit(limit + 5)}>
      {t("costs.moreVehicles")}
    </Button>}
  </section>;
}
