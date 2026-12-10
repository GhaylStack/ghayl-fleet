import { useId, useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import type { FleetPage } from "@/api/fleet";
import { useAuth } from "@/auth/use-auth";
import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api-client";
import { useFleet } from "./context";
import { FleetFields, FleetLoading, FleetPager, FleetSection } from "./ui";
import { useTripCalendarCopy } from "./trip-calendar-copy";

type Booking = { id: string; startUtc: string; endUtc: string; status: "scheduled" | "in-progress" };
const day = 86_400_000;
const base = "/api/v1/fleet/trips/";
const dayInput = (value: number) => new Date(value).toISOString().slice(0, 10);

function bounds(from: string, through: string) {
  const first = Date.parse(from + "T00:00:00Z");
  const last = Date.parse(through + "T00:00:00Z");
  if (!Number.isFinite(first) || !Number.isFinite(last) || last < first || last - first >= 31 * day) return null;
  return { fromUtc: new Date(first).toISOString(), toUtc: new Date(last + day).toISOString() };
}

function availabilityDates(from: string, until: string) {
  const first = Date.parse(from + "Z");
  const last = Date.parse(until + "Z");
  if (!Number.isFinite(first) || !Number.isFinite(last) || last <= first || last - first > 31 * day) return null;
  return { fromUtc: new Date(first).toISOString(), toUtc: new Date(last).toISOString() };
}

export function TripCalendarPanel() {
  const t = useTripCalendarCopy();
  const { i18n } = useTranslation("fleet");
  const { tenant, can } = useFleet();
  const { user, impersonation } = useAuth();
  const fieldId = useId();
  const [from, setFrom] = useState(() => dayInput(Date.now()));
  const [through, setThrough] = useState(() => dayInput(Date.now() + 6 * day));
  const [page, setPage] = useState(1);
  const [kind, setKind] = useState<"vehicle" | "driver">("vehicle");
  const [resource, setResource] = useState("");
  const [checkFrom, setCheckFrom] = useState(() => new Date().toISOString().slice(0, 16));
  const [checkUntil, setCheckUntil] = useState(() => new Date(Date.now() + 3_600_000).toISOString().slice(0, 16));
  const [requested, setRequested] = useState(0);
  const span = bounds(from, through);
  const dates = span ?? { fromUtc: "", toUtc: "" };
  const interval = availabilityDates(checkFrom, checkUntil);
  const checks = interval ?? { fromUtc: "", toUtc: "" };
  const scope = ["fleet", tenant, "trip-calendar", user?.id, impersonation?.actorUserId];
  const date = new Intl.DateTimeFormat(i18n.language, { dateStyle: "medium", timeStyle: "short", timeZone: "UTC" });
  const calendar = useQuery({
    queryKey: [...scope, span, page], enabled: !!span && can("View"), gcTime: 0, retry: false, refetchOnWindowFocus: "always",
    queryFn: ({ signal }) => apiFetch<FleetPage<Booking>>(base + "calendar?" + new URLSearchParams({
      ...dates, page: String(page), pageSize: "20",
    }), { signal, cache: "no-store" }),
  });
  const availability = useQuery({
    queryKey: [...scope, "availability", interval, kind, resource, requested],
    enabled: !!interval && !!resource && requested > 0 && can("Dispatch"), gcTime: 0, retry: false, refetchOnWindowFocus: "always",
    queryFn: ({ signal }) => apiFetch<{ busy: boolean }>(base + "availability?" + new URLSearchParams({
      ...checks, [kind + "Id"]: resource,
    }), { signal, cache: "no-store" }),
  });
  const changeDate = (update: (value: string) => void, value: string) => {
    update(value);
    setPage(1);
  };

  if (!can("View")) return null;
  return <FleetSection title={t("title")}>
    <div className="grid gap-4 sm:grid-cols-2">
      <label>{t("from")}<input className="fleet-input" type="date" dir="ltr" value={from}
        onChange={event => changeDate(setFrom, event.target.value)} /></label>
      <label>{t("through")}<input className="fleet-input" type="date" dir="ltr" value={through}
        onChange={event => changeDate(setThrough, event.target.value)} /></label>
    </div>
    <p className="my-3 text-sm" role={span ? undefined : "alert"}>{t("range")}</p>
    {span && (calendar.isPending || calendar.isFetching ? <FleetLoading /> : calendar.isError ? <p role="alert">{t("unavailable")}</p> : <>
      {calendar.data.items.length ? <ul className="grid gap-2">
        {calendar.data.items.map(item => <li key={item.id} className="flex flex-wrap items-center justify-between gap-2 rounded-md border p-3">
          <span className="font-semibold">{t(item.status === "scheduled" ? "scheduled" : "active")}</span>
          <span><bdi>{date.format(new Date(item.startUtc))}</bdi> – <bdi>{date.format(new Date(item.endUtc))}</bdi> UTC</span>
        </li>)}
      </ul> : <p role="status">{t("empty")}</p>}
      <FleetPager page={calendar.data.page} total={calendar.data.totalCount} pageSize={calendar.data.pageSize} onPage={setPage} />
    </>)}
    {can("Dispatch") && <div className="mt-4 space-y-3 border-t pt-4">
      <h3 className="font-semibold">{t("availability")}</h3>
      <div className="grid gap-4 sm:grid-cols-2">
        <label>{t("start")}<input className="fleet-input" type="datetime-local" dir="ltr" value={checkFrom}
          onChange={event => { setCheckFrom(event.target.value); setRequested(0); }} /></label>
        <label>{t("end")}<input className="fleet-input" type="datetime-local" dir="ltr" value={checkUntil}
          onChange={event => { setCheckUntil(event.target.value); setRequested(0); }} /></label>
      </div>
      {!interval && <p role="alert">{t("interval")}</p>}
      <label htmlFor={fieldId}>{t("subject")}</label>
      <select id={fieldId} className="fleet-input" value={kind} onChange={event => {
        setKind(event.target.value === "driver" ? "driver" : "vehicle");
        setResource("");
        setRequested(0);
      }}>
        <option value="vehicle">{t("vehicle")}</option><option value="driver">{t("driver")}</option>
      </select>
      <FleetFields key={kind} fields={[{ name: kind + "Id", type: kind }]}
        values={{ [kind + "Id"]: resource }} scopePermission="Dispatch"
        onChange={(_, value) => { setResource(String(value)); setRequested(0); }} />
      <Button variant="outline" disabled={!interval || !resource || availability.isFetching}
        onClick={() => setRequested(current => current + 1)}>{t("check")}</Button>
      {requested > 0 && (availability.isFetching ? <FleetLoading /> : availability.isError ||
        typeof availability.data?.busy !== "boolean" ? <p role="alert">{t("unavailable")}</p> :
        <p role="status">{t(availability.data.busy ? "busy" : "free")}</p>)}
    </div>}
  </FleetSection>;
}
