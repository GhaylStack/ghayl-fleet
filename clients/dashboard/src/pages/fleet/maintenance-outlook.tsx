import { useId, useState, useSyncExternalStore, type ReactNode } from "react";
import { useQuery } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import type { FleetRecord } from "@/api/fleet";
import { useAuth } from "@/auth/use-auth";
import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api-client";
import { useFleet } from "./context";
import { useFleetFormat } from "./hooks";
import { fleetKey, fromCanonical } from "./model";
import { toLocalInput } from "./units";
import { FleetLoading, FleetPager } from "./ui";
import { OutlookBrief } from "./outlook-brief";
import { useOutlookCopy } from "./maintenance-outlook-copy";
import type { MaintenanceOutlook } from "./maintenance-outlook-model";

function Fact({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="min-w-0">
      <dt className="text-xs text-[var(--color-muted-foreground)]">{label}</dt>
      <dd className="font-medium">{children}</dd>
    </div>
  );
}

function useMeasures() {
  const { settings } = useFleet();
  const { t } = useTranslation("fleet");
  const format = useFleetFormat();
  const unit = t(fleetKey("unit." + settings.distanceUnit));
  return {
    ...format,
    distance: (km: number, digits = 3) => (
      <bdi>
        {format.number(fromCanonical(km, "odometerKm", settings), digits)}{" "}
        {unit}
      </bdi>
    ),
  };
}

function SourceReadings({ evidence }: Pick<MaintenanceOutlook, "evidence">) {
  const { t } = useOutlookCopy();
  const format = useMeasures();
  const [page, setPage] = useState(1);
  const size = 8;
  const rows = [
    ...evidence.trips.map((row) => ({ ...row, kind: "trip" as const })),
    ...evidence.maintenance.map((row) => ({
      ...row,
      kind: "service" as const,
    })),
  ];
  const reading = (time: string | null, km: number | null) => (
    <>
      {time ? <bdi dir="ltr">{time}</bdi> : t("missing")} ·{" "}
      {km == null ? t("missing") : format.distance(km)}
    </>
  );
  return (
    <details className="space-y-3">
      <summary className="cursor-pointer font-medium">{t("sources")}</summary>
      <ul className="space-y-2">
        {rows.slice((page - 1) * size, page * size).map((item, index) => (
          <li
            key={index}
            className="space-y-1 rounded-lg border border-[var(--color-border)] p-3"
          >
            <p>
              {t(item.kind)} · <bdi dir="ltr">{item.id}</bdi> · {t("revision")}{" "}
              {item.revision}
            </p>
            {item.kind === "trip" ? (
              <>
                <p>
                  {t("from")} · {reading(item.startedOnUtc, item.startKm)}
                </p>
                <p>
                  {t("to")} · {reading(item.completedOnUtc, item.endKm)}
                </p>
              </>
            ) : (
              <p>
                {t("closed")} · {reading(item.closedOnUtc, item.completedKm)}
              </p>
            )}
          </li>
        ))}
      </ul>
      {rows.length > size && (
        <FleetPager
          page={page}
          total={rows.length}
          pageSize={size}
          onPage={setPage}
        />
      )}
    </details>
  );
}

const grid = "grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2";
function OutlookResult({ data }: { data: MaintenanceOutlook }) {
  const { t, reason } = useOutlookCopy();
  const { settings } = useFleet();
  const format = useMeasures();
  const { evidence, odometerStatus, odometerProjection: estimate } = data;
  const { rule, trips, maintenance } = evidence;
  const known = data.method === "elapsed-distance-v1";
  const projected =
    known &&
    odometerStatus === "estimated" &&
    estimate &&
    trips.length >= 3 &&
    trips.length <= 256 &&
    maintenance.length <= 256 &&
    rule.enabled &&
    !rule.retired &&
    rule.nextDueOdometerKm != null &&
    rule.nextDueOdometerKm > rule.odometerKm &&
    Number.isFinite(estimate.observedKm) &&
    estimate.observedKm > 0 &&
    Number.isFinite(estimate.meanKmPerElapsedDay) &&
    estimate.meanKmPerElapsedDay > 0 &&
    Date.parse(estimate.firstReadingUtc) <
      Date.parse(estimate.lastReadingUtc) &&
    Date.parse(estimate.lastReadingUtc) <= Date.parse(evidence.asOfUtc) &&
    Date.parse(estimate.estimatedThresholdUtc) > Date.parse(evidence.asOfUtc)
      ? estimate
      : null;
  // Use the server snapshot and workspace civil days, including across DST.
  const localDay = toLocalInput(evidence.asOfUtc, settings.timeZone).slice(0, 10);
  const days = rule.nextDueDate
    ? (Date.parse(rule.nextDueDate) - Date.parse(localDay)) / 86_400_000
    : null;
  const gap = (kind: "days" | "distance" | "hours", value: number | null) => {
    if (!rule.enabled || rule.retired || value == null || !Number.isFinite(value))
      return null;
    const amount = Math.abs(value);
    const label = value === 0
      ? t(kind === "days" ? "dueToday" : "reached")
      : t(value > 0 ? `${kind}Left` : `${kind}Past`);
    return (
      <span className={value <= 0
        ? "block text-xs font-semibold text-[var(--color-destructive)]"
        : "block text-xs text-[var(--color-muted-foreground)]"}>
        {label}
        {value !== 0 && (
          <> · {kind === "distance" ? format.distance(amount) : <bdi>{format.number(amount, 3)}</bdi>}</>
        )}
      </span>
    );
  };
  const instant = (value: string) => (
    <time dateTime={value} title={value}>
      {format.date(value, true)}
    </time>
  );
  return (
    <>
      <h3 className="font-semibold">{t("recorded")}</h3>
      <p>{t("independent")}</p>
      <dl className={grid}>
        <Fact label={t("date")}>
          {rule.nextDueDate ? format.date(rule.nextDueDate) : t("unset")}
          {gap("days", days)}
        </Fact>
        <Fact label={t("target")}>
          {rule.nextDueOdometerKm == null
            ? t("unset")
            : format.distance(rule.nextDueOdometerKm)}
          {gap("distance", rule.nextDueOdometerKm == null
            ? null : rule.nextDueOdometerKm - rule.odometerKm)}
        </Fact>
        <Fact label={t("hours")}>
          {rule.nextDueEngineHours == null
            ? t("unset")
            : format.number(rule.nextDueEngineHours, 3)}
          {gap("hours", rule.nextDueEngineHours == null
            ? null : rule.nextDueEngineHours - rule.engineHours)}
        </Fact>
        <Fact label={t("meter")}>{format.distance(rule.odometerKm)}</Fact>
        <Fact label={t("currentHours")}>
          {format.number(rule.engineHours, 3)}
        </Fact>
      </dl>
      {rule.hasActiveWorkOrder && <p>{t("activeOrder")}</p>}
      <div className="space-y-3 rounded-lg bg-[var(--color-primary-soft)] p-3">
        <h3 className="font-semibold">{t("estimate")}</h3>
        {projected ? (
          <>
            <p className="text-lg font-semibold" role="status">
              {instant(projected.estimatedThresholdUtc)} ·{" "}
              <bdi>{settings.timeZone}</bdi>
            </p>
            <p>{t("caution")}</p>
            <dl className={grid}>
              <Fact label={t("distance")}>
                {format.distance(projected.observedKm)}
              </Fact>
              <Fact label={t("rate")}>
                {format.distance(projected.meanKmPerElapsedDay, 6)}
              </Fact>
              <Fact label={t("first")}>
                {instant(projected.firstReadingUtc)}
              </Fact>
              <Fact label={t("last")}>{instant(projected.lastReadingUtc)}</Fact>
            </dl>
          </>
        ) : (
          <p role="status">{known ? reason(odometerStatus) : t("unknown")}</p>
        )}
      </div>
      <h3 className="font-semibold">{t("evidence")}</h3>
      <dl className={grid}>
        <Fact label={t("start")}>{instant(evidence.windowStartUtc)}</Fact>
        <Fact label={t("asOf")}>
          {instant(evidence.asOfUtc)} · <bdi>{settings.timeZone}</bdi>
        </Fact>
        <Fact label={t("rule")}>
          <bdi dir="ltr">{rule.ruleId}</bdi> · {t("revision")}{" "}
          {rule.ruleRevision}
        </Fact>
        <Fact label={t("vehicle")}>
          <bdi dir="ltr">{rule.vehicleId}</bdi> · {t("revision")}{" "}
          {rule.vehicleRevision}
        </Fact>
        <Fact label={t("trips")}>{trips.length}</Fact>
        <Fact label={t("maintenance")}>{maintenance.length}</Fact>
      </dl>
      {known && (
        <>
          <p>
            {t("methodLabel")} · <bdi dir="ltr">{data.method}</bdi>
          </p>
          <p>{t("method")}</p>
          <p>{t("limits")}</p>
          <p>{t("cap")}</p>
        </>
      )}
      <OutlookBrief key={evidence.asOfUtc} evidence={evidence} />
      {trips.length + maintenance.length > 0 && (
        <SourceReadings evidence={evidence} />
      )}
    </>
  );
}

function subscribeToAvailability(update: () => void) {
  document.addEventListener("visibilitychange", update);
  window.addEventListener("online", update);
  window.addEventListener("offline", update);
  return () => {
    document.removeEventListener("visibilitychange", update);
    window.removeEventListener("online", update);
    window.removeEventListener("offline", update);
  };
}

function OutlookWhileVisible({ record }: { record: FleetRecord }) {
  const { t } = useOutlookCopy();
  const available = useSyncExternalStore(
    subscribeToAvailability,
    () => document.visibilityState === "visible" && navigator.onLine,
    () => false,
  );
  // Unmount the observer when hidden or offline. Returning requires a fresh read.
  return available ? (
    <OutlookQuery record={record} />
  ) : (
    <p role="alert">{t("unavailable")}</p>
  );
}

function OutlookQuery({ record }: { record: FleetRecord }) {
  const { t } = useOutlookCopy();
  const { tenant } = useFleet();
  const { user, impersonation } = useAuth();
  const query = useQuery({
    queryKey: [
      "fleet",
      tenant,
      "maintenance-outlook",
      user?.id,
      impersonation?.actorUserId,
      record.id,
      record.revision,
    ],
    queryFn: ({ signal }) =>
      apiFetch<MaintenanceOutlook>(
        "/api/v1/fleet/maintenance-rules/" +
          encodeURIComponent(record.id) +
          "/outlook",
        { signal, cache: "no-store" },
      ),
    gcTime: 0,
    refetchOnMount: "always",
    refetchOnWindowFocus: "always",
    refetchOnReconnect: "always",
    refetchInterval: 60_000,
    retry: false,
  });
  const data = query.data,
    evidence = data?.evidence,
    rule = evidence?.rule;
  const consistent =
    rule &&
    rule.ruleId === record.id &&
    rule.vehicleId === record.vehicleId &&
    rule.ruleRevision === record.revision &&
    Number.isFinite(rule.odometerKm) &&
    Number.isFinite(rule.engineHours) &&
    Array.isArray(evidence?.trips) &&
    Array.isArray(evidence?.maintenance);
  return (
    <section
      aria-label={t("title")}
      className="min-w-0 space-y-3 rounded-xl border border-[var(--color-border)] p-4 text-sm leading-relaxed [overflow-wrap:anywhere]"
    >
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2 className="text-base font-semibold">{t("title")}</h2>
        <Button
          variant="outline"
          size="sm"
          disabled={query.isFetching}
          onClick={() => void query.refetch()}
        >
          {t("refresh")}
        </Button>
      </div>
      {query.isFetching ? (
        <FleetLoading />
      ) : query.fetchStatus === "paused" ||
        query.isError ||
        !data ||
        !consistent ? (
        <p role="alert">{t("unavailable")}</p>
      ) : (
        <OutlookResult data={data} />
      )}
    </section>
  );
}

export function MaintenanceOutlookPanel({ record }: { record: FleetRecord }) {
  const { t } = useOutlookCopy();
  const [open, setOpen] = useState(false);
  const id = useId();
  return (
    <div className="min-w-0 space-y-3">
      <Button
        variant="outline"
        aria-expanded={open}
        aria-controls={id}
        onClick={() => setOpen(!open)}
      >
        {open ? t("close") : t("open")}
      </Button>
      <div id={id} hidden={!open}>
        {open && <OutlookWhileVisible record={record} />}
      </div>
    </div>
  );
}
