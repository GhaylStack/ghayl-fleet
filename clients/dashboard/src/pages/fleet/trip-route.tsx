import { useEffect, useId, useRef, useState } from "react";
import type { FleetRecord, Vehicle } from "@/api/fleet";
import { tokenStore } from "@/auth/token-store";
import { decodeJwt } from "@/auth/jwt";
import { useAuth } from "@/auth/use-auth";
import { Button } from "@/components/ui/button";
import { apiFetch, ApiRequestError } from "@/lib/api-client";
import { useFleet } from "./context";
import { useFleetFormat } from "./hooks";
import { FleetFields } from "./ui";
import { useRouteCopy } from "./trip-route-copy";
import {
  coordinate,
  orderedStops,
  readPreview,
  type Preview,
  type PreviewFleetTripRouteRequest,
} from "./trip-route-model";

type Result = Preview | { status: "stale" | "loading" | "ready" | "bounds" };
const blank = (key: number) => ({ key, latitude: "", longitude: "" });

function EstimateResult({ result }: { result: Result | null }) {
  const t = useRouteCopy();
  const format = useFleetFormat();
  if (!result) return null;
  if (result.status !== "ok") return <p>{t(result.status)}</p>;
  return (
    <>
      <dl className="grid min-w-0 gap-3 sm:grid-cols-2">
        <div>
          <dt>{t("distance")}</dt>
          <dd className="font-semibold">
            {format.number(result.distanceMetres, 2)}
          </dd>
        </div>
        <div>
          <dt>{t("duration")}</dt>
          <dd className="font-semibold">
            {format.number(result.durationSeconds / 60, 2)}
          </dd>
        </div>
        <div>
          <dt>{t("dataset")}</dt>
          <dd>
            <bdi>{result.datasetRevision}</bdi>
          </dd>
        </div>
        <div>
          <dt>{t("credit")}</dt>
          <dd>
            <bdi>{result.attribution}</bdi>
          </dd>
        </div>
      </dl>
      <p>{t("limitsResult")}</p>
    </>
  );
}

function StopEditor({
  tripId,
  revision,
  scheduled,
}: {
  tripId: string;
  revision: number;
  scheduled: string | null;
}) {
  const t = useRouteCopy();
  const id = useId();
  const { tenant } = useFleet();
  const { user, impersonation } = useAuth();
  function currentSession() {
    const claims = decodeJwt(tokenStore.getAccessToken());
    return (
      !!claims &&
      tokenStore.getTenant() === tenant &&
      claims.tenant === tenant &&
      claims.sub === user?.id &&
      (claims.act_sub ?? null) === (impersonation?.actorUserId ?? null)
    );
  }
  const [vehicleId, setVehicleId] = useState(scheduled ?? "");
  const [rows, setRows] = useState([blank(1), blank(2)]);
  const [result, setResult] = useState<Result | null>(null);
  const next = useRef(3);
  const active = useRef<AbortController | null>(null);
  const busy = result?.status === "loading";
  useEffect(() => () => active.current?.abort(), []);
  function clearResult() {
    active.current?.abort();
    setResult(null);
  }
  async function estimate() {
    const stops = orderedStops(rows);
    if (!vehicleId) return setResult({ status: "ready" });
    if (!stops) return setResult({ status: "invalid-stops" });
    if (stops.some(({ latitude, longitude }) =>
      latitude < 23.607 || latitude > 23.632 || longitude < 58.548 || longitude > 58.581,
    )) return setResult({ status: "bounds" });
    active.current?.abort();
    const controller = new AbortController();
    active.current = controller;
    const init = {
      signal: controller.signal,
      cache: "no-store",
      redirect: "error",
    } as const;
    setResult({ status: "loading" });
    try {
      const vehicle = await apiFetch<Vehicle>(
        "/api/v1/fleet/vehicles/" + encodeURIComponent(vehicleId),
        init,
      );
      if (controller.signal.aborted) return;
      if (
        !currentSession() ||
        vehicle.id !== vehicleId ||
        vehicle.technicalStatus !== "ready" ||
        !Number.isSafeInteger(vehicle.revision) ||
        vehicle.revision < 1
      )
        return setResult({ status: "stale" });
      // POST only. Never put stops in URLs, query/mutation caches, analytics or error messages.
      const request: PreviewFleetTripRouteRequest = {
        tripRevision: revision,
        vehicleId,
        vehicleRevision: vehicle.revision,
        stops,
      };
      const response = await apiFetch<unknown>(
        "/api/v1/fleet/trips/" + encodeURIComponent(tripId) + "/route-preview",
        { ...init, method: "POST", body: JSON.stringify(request) },
      );
      if (!controller.signal.aborted)
        setResult(
          currentSession() ? readPreview(response) : { status: "stale" },
        );
    } catch (error) {
      if (!controller.signal.aborted)
        setResult({
          status:
            error instanceof ApiRequestError &&
            [401, 403, 404, 409].includes(error.status)
              ? "stale"
              : "unavailable",
        });
    }
  }
  return (
    <div className="space-y-3">
      <p>{t("scope")}</p>
      <p>{t("privacy")}</p>
      {scheduled ? (
        <p>{t("scheduled")}</p>
      ) : (
        <>
          <p>{t("ready")}</p>
          <FleetFields
            fields={[{ name: "vehicleId", type: "vehicle", required: true }]}
            values={{ vehicleId }}
            scopePermission="Dispatch"
            disabled={busy}
            onChange={(_, value) => {
              clearResult();
              setVehicleId(String(value));
            }}
          />
        </>
      )}
      <p id={id}>{t("limits")} {t("bounds")}</p>
      {rows.map((row, index) => (
        <fieldset
          key={row.key}
          disabled={busy}
          className="min-w-0 space-y-2 rounded-lg border border-[var(--color-border)] p-3"
        >
          <legend>
            {t("stop")} {index + 1}
          </legend>
          <div className="grid min-w-0 gap-2 sm:grid-cols-2">
            {(["latitude", "longitude"] as const).map((axis) => (
              <label key={axis} className="grid min-w-0 gap-1">
                {t(axis)}
                <input
                  required
                  dir="ltr"
                  autoComplete="off"
                  spellCheck={false}
                  aria-describedby={id}
                  aria-invalid={
                    (!!row[axis] || result?.status === "invalid-stops") &&
                    coordinate(row[axis], axis === "latitude" ? 90 : 180) ==
                      null
                  }
                  className="min-w-0 rounded-md border border-[var(--color-border)] bg-transparent p-2"
                  value={row[axis]}
                  onChange={(event) => {
                    clearResult();
                    setRows(
                      rows.map((item) =>
                        item.key === row.key
                          ? { ...item, [axis]: event.target.value }
                          : item,
                      ),
                    );
                  }}
                />
              </label>
            ))}
          </div>
          <Button
            type="button"
            variant="outline"
            disabled={rows.length <= 2}
            aria-label={t("remove") + " " + (index + 1)}
            onClick={() => {
              clearResult();
              setRows(rows.filter((item) => item.key !== row.key));
            }}
          >
            {t("remove")}
          </Button>
        </fieldset>
      ))}
      <div className="flex flex-wrap gap-2">
        <Button
          type="button"
          variant="outline"
          disabled={busy || rows.length >= 20}
          onClick={() => {
            clearResult();
            setRows([...rows, blank(next.current++)]);
          }}
        >
          {t("add")}
        </Button>
        <Button
          type="button"
          disabled={busy || !vehicleId}
          onClick={() => void estimate()}
        >
          {t("estimate")}
        </Button>
      </div>
      <div role="status" aria-atomic="true" className="space-y-2">
        <EstimateResult result={result} />
      </div>
    </div>
  );
}

function Disclosure({
  record,
  revision,
  scheduled,
}: {
  record: FleetRecord;
  revision: number;
  scheduled: string | null;
}) {
  const t = useRouteCopy();
  const [open, setOpen] = useState(false);
  const [attempt, setAttempt] = useState(0);
  const [status, setStatus] = useState<"checking" | "disabled" | "unavailable" | "enabled">("checking");
  const id = useId();
  useEffect(() => {
    const controller = new AbortController();
    void apiFetch<{ enabled: boolean; dataset: string | null }>(
      "/api/v1/fleet/trips/route-coverage",
      { signal: controller.signal, cache: "no-store", redirect: "error" },
    ).then((coverage) => {
      if (!controller.signal.aborted)
        setStatus(coverage?.enabled === true && coverage.dataset === "mutrah-20261209"
          ? "enabled" : "disabled");
    }).catch(() => {
      if (!controller.signal.aborted) setStatus("unavailable");
    });
    return () => controller.abort();
  }, [attempt]);
  if (status !== "enabled") return (
    <div className="space-y-2">
      <p role="status">{t(status)}</p>
      {status !== "checking" && (
        <Button type="button" variant="outline" onClick={() => {
          setStatus("checking");
          setAttempt((value) => value + 1);
        }}>{t("retry")}</Button>
      )}
    </div>
  );
  return (
    <>
      <p>{t("coverage")}</p>
      <p dir="ltr" className="text-xs">
        <a href="https://www.openstreetmap.org/copyright" target="_blank" rel="noopener noreferrer" className="underline">{t("contributors")}</a>
        {" · "}
        <a href="https://opendatacommons.org/licenses/odbl/1-0/" target="_blank" rel="noopener noreferrer" className="underline">{t("license")}</a>
      </p>
      <Button
        type="button"
        variant="outline"
        aria-expanded={open}
        aria-controls={id}
        onClick={() => setOpen(!open)}
      >
        {open ? t("close") : t("open")}
      </Button>
      <div id={id} hidden={!open}>
        {open && (
          <StopEditor
            tripId={record.id}
            revision={revision}
            scheduled={scheduled}
          />
        )}
      </div>
    </>
  );
}

export function TripRoutePanel({ record }: { record: FleetRecord }) {
  const t = useRouteCopy();
  const { can, tenant } = useFleet();
  const { user, impersonation } = useAuth();
  const revision = record.revision;
  const scheduled =
    typeof record.vehicleId === "string" ? record.vehicleId : null;
  const end = Date.parse(String(record.endUtc));
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    if (!Number.isFinite(end) || end <= now) return;
    const timer = window.setTimeout(
      () => setNow(Date.now()),
      Math.min(2_147_483_647, Math.max(1, end - Date.now())),
    );
    return () => window.clearTimeout(timer);
  }, [end, now]);
  if (
    !can("Dispatch") ||
    !user?.id ||
    !revision ||
    end <= now ||
    !(Date.parse(String(record.startUtc)) < end) ||
    !(
      (record.status === "approved" && record.vehicleId == null) ||
      (record.status === "scheduled" && scheduled)
    )
  )
    return null;
  return (
    <section
      aria-label={t("title")}
      className="min-w-0 space-y-3 rounded-xl border border-[var(--color-border)] p-4 text-sm leading-relaxed [overflow-wrap:anywhere]"
    >
      <h2 className="font-semibold">{t("title")}</h2>
      <Disclosure
        key={JSON.stringify([
          tenant,
          user.id,
          impersonation?.actorUserId,
          record.id,
          revision,
          scheduled,
        ])}
        record={record}
        revision={revision}
        scheduled={scheduled}
      />
    </section>
  );
}
