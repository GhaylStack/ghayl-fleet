import { useEffect, useRef, useState, type ReactNode } from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import type { FleetPage } from "@/api/fleet";
import { useAuth } from "@/auth/use-auth";
import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api-client";
import { useFleet } from "./context";
import { useFleetFormat } from "./hooks";
import { FleetError, FleetFields, FleetLoading, FleetPager, FleetSection, VehicleLink } from "./ui";
import { ChargingEditor } from "./charging-editor";
import { ChargingImport } from "./charging-import";
import { useChargingCopy } from "./charging-copy";
import { originalTime, type ChargingEvent, type ChargingRevision, type ChargingValues } from "./charging-model";

const endpoint = "/api/v1/fleet/charging-events";
const pageSize = 12;
const idPath = (id: string) => endpoint + "/" + encodeURIComponent(id);
const queryString = (page: number, vehicleId?: string) => new URLSearchParams({
  page: String(page), pageSize: String(pageSize), ...(vehicleId ? { vehicleId } : {}),
});

function useScope() {
  const { tenant } = useFleet();
  const { user, impersonation } = useAuth();
  return ["fleet", tenant, "charging", user?.id, impersonation?.actorUserId] as const;
}

function Facts({ row, children }: { row: ChargingValues; children?: ReactNode }) {
  const t = useChargingCopy();
  const format = useFleetFormat();
  return <dl className="grid min-w-0 gap-3 text-sm sm:grid-cols-2 lg:grid-cols-3">
    <div><dt>{t("start")}</dt><dd><bdi dir="ltr">{originalTime(row.startedOnUtc, row.startOffsetMinutes)}</bdi></dd></div>
    <div><dt>{t("end")}</dt><dd><bdi dir="ltr">{originalTime(row.endedOnUtc, row.endOffsetMinutes)}</bdi></dd></div>
    <div><dt>{t("place")}</dt><dd dir="auto">{row.location || "—"}</dd></div>
    <div><dt>{t("energy")}</dt><dd className="font-semibold"><bdi>{format.number(row.energyKwh, 3)}</bdi></dd></div>
    <div><dt>{t("cost")}</dt><dd className="font-semibold"><bdi dir="ltr">{format.number(row.totalCost, 3)} {row.currency}</bdi></dd></div>
    <div><dt>{t("revision")}</dt><dd>{row.revision}</dd></div>
    {children}
  </dl>;
}

function Results<T>({ data, change, empty, render }: {
  data: FleetPage<T>; change: (page: number) => void; empty: string; render: (item: T) => ReactNode;
}) {
  return <div className="grid min-w-0 gap-4">
    {data.items.length ? data.items.map(render) : <p role="status">{empty}</p>}
    <FleetPager page={data.page} total={data.totalCount} pageSize={data.pageSize} onPage={change} />
  </div>;
}

function History({ id }: { id: string }) {
  const t = useChargingCopy();
  const format = useFleetFormat();
  const [page, setPage] = useState(1);
  const query = useQuery({
    queryKey: [...useScope(), id, "revisions", page],
    queryFn: () => apiFetch<FleetPage<ChargingRevision>>(idPath(id) + "/revisions?" + queryString(page)),
    gcTime: 0,
  });
  return <FleetSection title={t("history")}>
    {query.isPending ? <FleetLoading /> : query.isError
      ? <FleetError error={query.error} retry={() => void query.refetch()} />
      : <Results data={query.data} change={setPage} empty={t("emptyHistory")} render={row =>
        <article key={row.revision} className="rounded-lg border p-4">
          <Facts row={row}>
            <div><dt>{t("recorded")}</dt><dd>{format.date(row.recordedOnUtc, true)}</dd></div>
            {row.recordedBy && <div><dt>{t("actor")}</dt><dd dir="auto">{row.recordedBy}</dd></div>}
            {row.reason && <div><dt>{t("reason")}</dt><dd dir="auto">{row.reason}</dd></div>}
          </Facts>
        </article>} />}
  </FleetSection>;
}

function Details({ id, edit }: { id: string; edit: (event: ChargingEvent) => void }) {
  const t = useChargingCopy();
  const { can } = useFleet();
  const query = useQuery({
    queryKey: [...useScope(), id],
    queryFn: () => apiFetch<ChargingEvent>(idPath(id)),
    gcTime: 0,
  });
  if (query.isPending) return <FleetLoading />;
  if (query.isError) return <FleetError error={query.error} retry={() => void query.refetch()} />;
  const event = query.data;
  return <>
    <FleetSection title={t("detail")}>
      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
        <VehicleLink id={event.vehicleId} />
        {can("Manage") && <Button onClick={() => edit(event)}>{t("edit")}</Button>}
      </div>
      <Facts row={event}>
        <div><dt>{t("source")}</dt><dd>{event.source === "manual" || event.source === "csv" ? t(event.source) : <bdi>{event.source}</bdi>}</dd></div>
      </Facts>
    </FleetSection>
    <History id={id} />
  </>;
}

function Sessions({ page, vehicleId, setPage, open }: {
  page: number; vehicleId: string; setPage: (page: number) => void; open: (id: string) => void;
}) {
  const t = useChargingCopy();
  const query = useQuery({
    queryKey: [...useScope(), "list", { page, vehicleId }],
    queryFn: () => apiFetch<FleetPage<ChargingEvent>>(endpoint + "?" + queryString(page, vehicleId)),
    gcTime: 0,
  });
  if (query.isPending) return <FleetLoading />;
  if (query.isError) return <FleetError error={query.error} retry={() => void query.refetch()} />;
  return <Results data={query.data} change={setPage} empty={t("empty")} render={row =>
    <article key={row.id} className="grid min-w-0 gap-4 rounded-lg border p-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <VehicleLink id={row.vehicleId} />
        <Button variant="outline" onClick={() => open(row.id)}
          aria-label={t("open") + " · " + originalTime(row.startedOnUtc, row.startOffsetMinutes)}>
          {t("open")}
        </Button>
      </div>
      <Facts row={row} />
    </article>} />;
}

type Screen = { kind: "list" } | { kind: "detail"; id: string; saved?: boolean }
  | { kind: "editor"; original?: ChargingEvent } | { kind: "import" };

function ChargingWorkspace() {
  const t = useChargingCopy();
  const { tenant, can } = useFleet();
  const client = useQueryClient();
  const [page, setPage] = useState(1);
  const [vehicleId, setVehicleId] = useState("");
  const [screen, show] = useState<Screen>({ kind: "list" });
  const heading = useRef<HTMLHeadingElement>(null);
  useEffect(() => { heading.current?.focus(); }, [screen]);
  const filter = (id: string) => { setVehicleId(id); setPage(1); };
  const back = () => show({ kind: "list" });
  const saved = (event: ChargingEvent) => {
    void client.invalidateQueries({ queryKey: ["fleet", tenant] });
    if (screen.kind === "editor" && !screen.original) filter("");
    show({ kind: "detail", id: event.id, saved: true });
  };
  return <div className="grid min-w-0 gap-5 [overflow-wrap:anywhere]">
    <h1 tabIndex={-1} ref={heading} className="text-2xl font-semibold">
      {screen.kind === "editor" ? t(screen.original ? "edit" : "add") : t(screen.kind === "import" ? "importTitle" : "title")}
    </h1>
    {screen.kind === "list" ? <>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <p>{t("intro")}</p>
        {can("Manage") && <div className="flex flex-wrap gap-2">
          <Button onClick={() => show({ kind: "editor" })}>{t("add")}</Button>
          <Button variant="outline" onClick={() => show({ kind: "import" })}>{t("importTitle")}</Button>
        </div>}
      </div>
      <FleetSection title={t("filter")}>
        <FleetFields fields={[{ name: "vehicleId", type: "vehicle" }]}
          scopePermission="View" values={{ vehicleId }} onChange={(_, value) => filter(String(value))} />
      </FleetSection>
      <Sessions page={page} vehicleId={vehicleId} setPage={setPage} open={id => show({ kind: "detail", id })} />
    </> : screen.kind === "detail" ? <>
      <div><Button variant="outline" onClick={back}>{t("back")}</Button></div>
      {screen.saved && <p role="status">{t("saved")}</p>}
      <Details id={screen.id} edit={original => show({ kind: "editor", original })} />
    </> : screen.kind === "import" && can("Manage") ? <FleetSection>
      <ChargingImport onClose={back} onSaved={() => {
        filter("");
        void client.invalidateQueries({ queryKey: ["fleet", tenant] });
      }} />
    </FleetSection> : screen.kind === "editor" && can("Manage") ? <FleetSection>
      <ChargingEditor original={screen.original} onSaved={saved}
        onCancel={() => screen.original ? show({ kind: "detail", id: screen.original.id }) : back()} />
    </FleetSection> : <Button onClick={back}>{t("back")}</Button>}
  </div>;
}

export function FleetChargingPage() {
  const scope = useScope();
  const { can } = useFleet();
  return can("View") ? <ChargingWorkspace key={JSON.stringify(scope)} /> : null;
}
