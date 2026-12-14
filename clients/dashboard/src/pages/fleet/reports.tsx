import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { Link } from "react-router-dom";
import { useTranslation } from "react-i18next";
import { ChartNoAxesCombined } from "lucide-react";
import { fleetReport, type FleetRecord } from "@/api/fleet";
import { useAuth } from "@/auth/use-auth";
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
import { toLocalInput } from "./model";
import { FleetCosts } from "./costs";
import { FleetReportExport } from "./report-export";
export function FleetReports() {
  const { t, i18n } = useTranslation("fleet");
  const local = (en: string, ar: string) => i18n.language.startsWith("ar") ? ar : en;
  const { tenant, settings } = useFleet();
  const { user, impersonation } = useAuth();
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
    queryKey: ["fleet", tenant, "reports", range, user?.id, impersonation?.actorUserId],
    queryFn: () => fleetReport(range.from, range.to),
  });
  const data = query.data;
  const datesUnapplied = dates.from !== range.from || dates.to !== range.to;
  return (
    <div className="space-y-5">
      <EntityPageHeader
        icon={ChartNoAxesCombined}
        title={t("reports.title")}
        description={t("reports.description")}
      >
        <FleetReportExport id="fleet-summary" from={range.from} to={range.to}
          disabled={query.isFetching || query.isError || datesUnapplied || !data?.vehicles.length} />
        {user?.permissions.includes("Permissions.Reporting.View") && <Button asChild variant="ghost" size="sm">
          <Link to="/reports">{t("reports.reportCenter")}</Link>
        </Button>}
      </EntityPageHeader>
      <FleetSection>
        <form
          className="flex flex-wrap items-end gap-4"
          onSubmit={(event) => {
            event.preventDefault();
            if (dates.to < dates.from || Date.parse(dates.to) - Date.parse(dates.from) > 366 * 86_400_000) {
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
              min="1900-01-01"
              max="2200-12-31"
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
              max="2200-12-31"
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
            {t("reports.invalidDates")} {local("Use at most 367 days.", "اختر فترة لا تتجاوز ٣٦٧ يومًا.")}
          </p>
        )}
        <p role="status" className="mt-4 text-sm">
          {local("Applied dates", "التواريخ المطبّقة")} · <bdi>{format.date(range.from)} – {format.date(range.to)}</bdi>
          {" · "}<bdi>{settings.timeZone}</bdi>
          {datesUnapplied && <span className="ms-2 font-medium">
            {local("Apply your changes to update the report and its exports.", "طبّق التغييرات لتحديث التقرير وملفات التصدير.")}
          </span>}
        </p>
        <p className="mt-2 text-xs leading-relaxed text-[var(--color-muted-foreground)]">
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
                    fuelCost: format.money(vehicle.fuelCost, data.currency),
                    maintenanceCost: format.money(vehicle.maintenanceCost, data.currency),
                  })) as FleetRecord[]
                }
                columns={[
                  { name: "vehicleId", type: "vehicle" },
                  { name: "distanceKm", type: "distance" },
                  { name: "fuelLitres", type: "volume" },
                  { name: "fuelCost" },
                  { name: "maintenanceCost" },
                ]}
              />
            ) : (
              <FleetEmpty />
            )}
          </>
        )
      )}
      <FleetCosts from={range.from} to={range.to} exportDisabled={datesUnapplied} />
    </div>
  );
}
