import { Link } from "react-router-dom";
import { useQuery } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import {
  ArrowUpRight,
  CalendarClock,
  CarFront,
  CheckCircle2,
  ClipboardCheck,
  Fuel,
  LayoutDashboard,
  Plus,
  RefreshCw,
  Route,
  Settings2,
  Wrench,
} from "lucide-react";
import { fleetSummary, type FleetAlert } from "@/api/fleet";
import { EntityPageHeader } from "@/components/list/entity-shell";
import { Button } from "@/components/ui/button";
import {
  FleetError,
  FleetLoading,
  FleetSection,
  Metric,
  ValueLabel,
} from "./ui";
import { useFleetFormat } from "./hooks";
import { useFleet } from "./context";
import { fleetKey } from "./model";
function alertPath(alert: FleetAlert) {
  const entity = alert.entityType.toLowerCase();
  if (entity === "vehicle") return `/fleet/vehicles/${alert.entityId}`;
  if (entity === "driver") return "/fleet/drivers";
  if (entity === "trip") return "/fleet/trips?status=pending-approval";
  if (entity === "part") return "/fleet/parts";
  if (entity === "service-plan" || entity === "serviceplan")
    return "/fleet/service-plans";
  return "/fleet/work-orders";
}
export function FleetOverview() {
  const { t, i18n } = useTranslation("fleet");
  const { tenant, can, settings } = useFleet();
  const format = useFleetFormat();
  const query = useQuery({
    queryKey: ["fleet", tenant, "summary"],
    queryFn: fleetSummary,
    staleTime: 15_000,
  });
  const quick = [
    { resource: "vehicles", icon: CarFront, permission: "Manage" },
    { resource: "trips", icon: Route, permission: "Dispatch" },
    { resource: "work-orders", icon: Wrench, permission: "Maintain" },
    { resource: "inspections", icon: ClipboardCheck, permission: "Maintain" },
    { resource: "fuel-entries", icon: Fuel, permission: "Dispatch" },
    { resource: "service-plans", icon: CalendarClock, permission: "Maintain" },
  ];
  if (query.isPending) return <FleetLoading />;
  if (query.isError)
    return (
      <FleetError error={query.error} retry={() => void query.refetch()} />
    );
  const data = query.data;
  return (
    <div className="space-y-6">
      <EntityPageHeader
        icon={LayoutDashboard}
        title={t("overview.title")}
        description={settings.workspaceName || t("overview.description")}
      >
        <Button
          variant="outline"
          size="icon"
          aria-label={t("common.refresh")}
          disabled={query.isFetching}
          onClick={() => void query.refetch()}
        >
          <RefreshCw
            className={query.isFetching ? "size-4 animate-spin" : "size-4"}
          />
        </Button>
        {can("Settings") && (
          <Button asChild variant="outline" size="sm">
            <Link to="/fleet/settings">
              <Settings2 className="size-4" />
              {t("overview.configure")}
            </Link>
          </Button>
        )}
      </EntityPageHeader>
      {data.totalVehicles === 0 && (
        <section className="flex flex-col justify-between gap-5 rounded-2xl border border-[var(--color-primary)]/20 bg-[var(--color-primary-soft)] p-6 sm:flex-row sm:items-center">
          <div className="max-w-xl">
            <p className="text-xs font-semibold uppercase tracking-wider text-[var(--color-primary)]">
              <ValueLabel value={settings.mode} />
            </p>
            <h2 className="mt-2 text-xl font-semibold">
              {t("overview.welcome")}
            </h2>
            <p className="mt-2 text-sm leading-relaxed text-[var(--color-muted-foreground)]">
              {t("overview.welcomeBody")}
            </p>
          </div>
          {can("Manage") && (
            <div className="flex flex-wrap gap-2">
              <Button asChild><Link to="/fleet/setup">{t("setup.start")}</Link></Button>
              <Button asChild variant="outline"><Link to="/fleet/vehicles?add=1"><Plus className="size-4" />{t("vehicles.add")}</Link></Button>
            </div>
          )}
        </section>
      )}
      <div className="grid grid-cols-2 gap-3 xl:grid-cols-4">
        <Metric
          title={t("metric.totalVehicles")}
          value={format.number(data.totalVehicles, 0)}
          to="/fleet/vehicles"
        />
        <Metric
          title={t("metric.availableVehicles")}
          value={format.number(data.availableVehicles, 0)}
          to="/fleet/vehicles"
        />
        <Metric
          title={t("metric.activeTrips")}
          value={format.number(data.activeTrips, 0)}
          to="/fleet/trips?status=in-progress"
        />
        <Metric
          title={t("metric.openWorkOrders")}
          value={format.number(data.openWorkOrders, 0)}
          to="/fleet/work-orders?status=open"
        />
      </div>
      {quick.some((item) => can(item.permission)) && (
        <FleetSection title={t("overview.quickAdd")}>
          <div className="flex flex-wrap gap-2">
            {quick
              .filter((item) => can(item.permission))
              .map(({ resource, icon: Icon }) => (
                <Button asChild key={resource} variant="outline" size="sm">
                  <Link to={`/fleet/${resource}?add=1`}>
                    <Icon className="size-4" />
                    {t(fleetKey(`${resource}.add`))}
                  </Link>
                </Button>
              ))}
          </div>
        </FleetSection>
      )}
      <div className="grid gap-5 lg:grid-cols-[1.2fr_1fr]">
        <FleetSection title={t("overview.actionCenter")}>
          <div className="mb-4 grid grid-cols-3 gap-3">
            {[
              {
                key: "overdueServices",
                value: data.overdueServices,
                to: "/fleet/service-plans",
              },
              {
                key: "pendingTrips",
                value: data.pendingTrips,
                to: "/fleet/trips?status=pending-approval",
              },
              {
                key: "lowStockParts",
                value: data.lowStockParts,
                to: "/fleet/parts",
              },
            ].map((item) => (
              <Link
                key={item.key}
                to={item.to}
                className="rounded-lg bg-[var(--color-muted)] p-3"
              >
                <p className="text-lg font-semibold tabular-nums">
                  {format.number(item.value, 0)}
                </p>
                <p className="mt-1 text-xs text-[var(--color-muted-foreground)]">
                  {t(fleetKey(`metric.${item.key}`))}
                </p>
              </Link>
            ))}
          </div>
          {data.alerts.length === 0 ? (
            <div className="flex items-center gap-3 py-7 text-sm text-[var(--color-muted-foreground)]">
              <CheckCircle2 className="size-5 text-[var(--color-success)]" />
              {t("overview.noAlerts")}
            </div>
          ) : (
            <ul className="divide-y divide-[var(--color-border)]">
              {data.alerts.slice(0, 10).map((alert, index) => (
                <li key={`${alert.kind}-${alert.entityId}-${index}`}>
                  <Link
                    to={alertPath(alert)}
                    className="flex items-start gap-3 py-3.5"
                  >
                    <span
                      aria-hidden
                      className={`mt-1.5 size-2 shrink-0 rounded-full ${alert.severity === "critical" || alert.severity === "danger" ? "bg-[var(--color-destructive)]" : "bg-[var(--color-warning)]"}`}
                    />
                    <div className="min-w-0 flex-1">
                      <p className="text-sm font-medium">
                        {t(
                          i18n.exists(`alert.${alert.kind}`, { ns: "fleet" })
                            ? fleetKey(`alert.${alert.kind}`)
                            : "alert.default",
                        )}
                      </p>
                      <p className="mt-1 text-xs text-[var(--color-muted-foreground)]">
                        {alert.title}
                      </p>
                      {alert.dueDate && (
                        <p className="mt-1 text-xs text-[var(--color-muted-foreground)]">
                          {format.date(alert.dueDate)}
                        </p>
                      )}
                    </div>
                    <ArrowUpRight className="mt-1 size-4 shrink-0 text-[var(--color-muted-foreground)] rtl:-scale-x-100" />
                  </Link>
                </li>
              ))}
            </ul>
          )}
        </FleetSection>
        <FleetSection title={t("overview.recentActivity")}>
          {data.recentActivity.length ? (
            <ul className="space-y-5">
              {data.recentActivity.slice(0, 7).map((activity) => (
                <li key={activity.id} className="flex gap-3">
                  <span
                    aria-hidden
                    className="mt-1.5 size-2 shrink-0 rounded-full bg-[var(--color-primary)]/60"
                  />
                  <div className="min-w-0">
                    <p className="text-sm">
                      <span className="font-medium">
                        <ValueLabel value={activity.action} />
                      </span>
                      <span className="mx-1.5 text-[var(--color-muted-foreground)]">
                        ·
                      </span>
                      <ValueLabel value={activity.entityType} />
                    </p>
                    <p className="mt-1 text-xs text-[var(--color-muted-foreground)]">
                      {activity.summary}
                    </p>
                    <p className="mt-1 text-[11px] text-[var(--color-muted-foreground)]">
                      {format.date(activity.createdOnUtc, true)}
                    </p>
                  </div>
                </li>
              ))}
            </ul>
          ) : (
            <p className="py-8 text-sm text-[var(--color-muted-foreground)]">
              {t("overview.noActivity")}
            </p>
          )}
          <Button asChild variant="link" className="mt-4 px-0">
            <Link to="/fleet/activity">
              {t("activity.title")}
              <ArrowUpRight className="size-4 rtl:-scale-x-100" />
            </Link>
          </Button>
        </FleetSection>
      </div>
      <div className="grid gap-3 sm:grid-cols-3">
        <Metric
          title={t("metric.fuelCostThisMonth")}
          value={
            <bdi className="text-xl">
              {format.money(data.fuelCostThisMonth, data.currency)}
            </bdi>
          }
          to="/fleet/fuel-entries"
        />
        <Metric
          title={t("metric.maintenanceCostThisMonth")}
          value={
            <bdi className="text-xl">
              {format.money(data.maintenanceCostThisMonth, data.currency)}
            </bdi>
          }
          to="/fleet/reports"
        />
        <Metric
          title={t("metric.readinessPercent")}
          value={`${format.number(data.readinessPercent)}%`}
          detail={t("metric.readyDetail", {
            ready: format.number(data.readyVehicles),
            total: format.number(data.totalVehicles),
          })}
          to="/fleet/vehicles?status=ready"
        />
      </div>
    </div>
  );
}
