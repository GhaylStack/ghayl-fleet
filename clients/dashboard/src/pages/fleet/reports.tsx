import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { ChartNoAxesCombined, Download } from "lucide-react";
import { fleetReport, type FleetRecord } from "@/api/fleet";
import { EntityPageHeader } from "@/components/list/entity-shell";
import { Field } from "@/components/list/field";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import {
  FleetEmpty,
  FleetError,
  FleetLoading,
  FleetSection,
  FleetTable,
  Metric,
} from "./ui";
import { useFleetFormat } from "./hooks";
import { useFleet } from "./context";
import { csvCell, downloadFile } from "./csv";
import { fleetKey, toLocalInput } from "./model";
import { FleetCosts } from "./costs";
export function FleetReports() {
  const { t } = useTranslation("fleet");
  const { tenant, settings } = useFleet();
  const format = useFleetFormat();
  const today = toLocalInput(new Date().toISOString(), settings.timeZone).slice(
    0,
    10,
  );
  const [dates, setDates] = useState({
    from: `${today.slice(0, 7)}-01`,
    to: today,
  });
  const [range, setRange] = useState(dates);
  const [invalid, setInvalid] = useState(false);
  const query = useQuery({
    queryKey: ["fleet", tenant, "reports", range],
    queryFn: () => fleetReport(range.from, range.to),
  });
  const data = query.data;
  const exportReport = () => {
    if (!data) return;
    const keys = [
      "code",
      "registration",
      "distanceKm",
      "fuelLitres",
      "fuelCost",
      "maintenanceCost",
    ] as const;
    const lines = [
      keys
        .map((key) => {
          const unit =
            key === "distanceKm"
              ? t("unit.km")
              : key === "fuelLitres"
                ? t("unit.litre")
                : key.endsWith("Cost")
                  ? data.currency
                  : "";
          return csvCell(
            `${t(fleetKey(`field.${key}`))}${unit ? ` (${unit})` : ""}`,
          );
        })
        .join(","),
      ...data.vehicles.map((vehicle) =>
        keys.map((key) => csvCell(vehicle[key])).join(","),
      ),
    ];
    downloadFile(
      new Blob(["\uFEFF", lines.join("\r\n")], {
        type: "text/csv;charset=utf-8",
      }),
      `fleet-report-${range.from}-${range.to}.csv`,
    );
  };
  return (
    <div className="space-y-5">
      <EntityPageHeader
        icon={ChartNoAxesCombined}
        title={t("reports.title")}
        description={t("reports.description")}
      >
        <Button
          variant="outline"
          size="sm"
          disabled={!data?.vehicles.length}
          onClick={exportReport}
        >
          <Download className="size-4" />
          {t("export.vehicles")}
        </Button>
      </EntityPageHeader>
      <FleetSection>
        <form
          className="flex flex-wrap items-end gap-4"
          onSubmit={(event) => {
            event.preventDefault();
            if (dates.to < dates.from) {
              setInvalid(true);
              return;
            }
            setInvalid(false);
            setRange(dates);
          }}
        >
          <Field id="report-from" label={t("reports.from")}>
            <Input
              id="report-from"
              type="date"
              required
              value={dates.from}
              onChange={(event) =>
                setDates((previous) => ({
                  ...previous,
                  from: event.target.value,
                }))
              }
            />
          </Field>
          <Field id="report-to" label={t("reports.to")}>
            <Input
              id="report-to"
              type="date"
              required
              min={dates.from}
              value={dates.to}
              onChange={(event) =>
                setDates((previous) => ({
                  ...previous,
                  to: event.target.value,
                }))
              }
            />
          </Field>
          <Button type="submit" disabled={query.isFetching}>
            {t("reports.apply")}
          </Button>
        </form>
        {invalid && (
          <p
            role="alert"
            className="mt-3 text-sm text-[var(--color-destructive)]"
          >
            {t("reports.invalidDates")}
          </p>
        )}
        <p className="mt-4 text-xs leading-relaxed text-[var(--color-muted-foreground)]">
          {t("reports.actualOnly")}
        </p>
      </FleetSection>
      {query.isPending ? (
        <FleetLoading />
      ) : query.isError ? (
        <FleetError error={query.error} retry={() => void query.refetch()} />
      ) : (
        data && (
          <>
            <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
              <Metric
                title={t("metric.completedTrips")}
                value={format.number(data.completedTrips, 0)}
              />
              <Metric
                title={t("metric.distanceKm")}
                value={
                  <bdi className="text-xl">
                    {format.distance(data.distanceKm)}
                  </bdi>
                }
              />
              <Metric
                title={t("metric.fuelLitres")}
                value={
                  <span className="text-xl">
                    {format.volume(data.fuelLitres)}
                  </span>
                }
              />
              <Metric
                title={t("metric.fuelMaintenanceCost")}
                value={
                  <span className="text-xl">
                    {format.money(
                      data.fuelCost + data.maintenanceCost,
                      data.currency,
                    )}
                  </span>
                }
              />
            </div>
            <h2 className="pt-2 text-base font-semibold">
              {t("reports.vehicleCosts")}
            </h2>
            {data.vehicles.length ? (
              <FleetTable
                caption={t("reports.vehicleCosts")}
                rows={
                  data.vehicles.map((vehicle) => ({
                    id: vehicle.vehicleId,
                    ...vehicle,
                  })) as FleetRecord[]
                }
                columns={[
                  { name: "vehicleId", type: "vehicle" },
                  { name: "distanceKm", type: "distance" },
                  { name: "fuelLitres", type: "volume" },
                  { name: "fuelCost", type: "money" },
                  { name: "maintenanceCost", type: "money" },
                ]}
              />
            ) : (
              <FleetEmpty />
            )}
          </>
        )
      )}
      <FleetCosts from={range.from} to={range.to} />
    </div>
  );
}
