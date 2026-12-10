import { useId, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import {
  fleetUnits,
  fleetWrite,
  type FleetRecord,
  type FleetPage,
} from "@/api/fleet";
import { useAuth } from "@/auth/use-auth";
import { Button } from "@/components/ui/button";
import { apiFetch, ApiRequestError } from "@/lib/api-client";
import { useFleet } from "./context";
import { FleetLoading, FleetPager } from "./ui";
import { useRuleCopy } from "./rule-template-copy";

type Mode = "copy" | "follow";
type Binding = {
  mode: Mode;
  templateId: string | null;
  version: number | null;
};
type Version = {
  templateId: string;
  version: number;
  definition: {
    name: string;
    intervalDays: number | null;
    intervalKm: number | null;
    intervalEngineHours: number | null;
    priority: "low" | "normal" | "high" | "critical";
    blocksOperation: boolean;
  };
};
type Source = { id: string; unitId: string | null; currentVersion: Version };
type Rule = {
  id: string;
  revision: number;
  vehicleId: string;
  unitId: string | null;
  activeWorkOrderId: string | null;
};
type Command = { action: "apply" | "advance" | "detach"; body: object };
const get = <T,>(path: string, signal: AbortSignal) =>
  apiFetch<T>("/api/v1/fleet/" + path, { signal, cache: "no-store" });
const opts = { gcTime: 0, retry: false } as const;
const input = "fleet-input w-full min-w-0";
function Confirm({ label }: { label: string }) {
  const { c } = useRuleCopy();
  const [ok, setOk] = useState(false);
  return (
    <>
      <label className="flex items-start gap-2">
        <input
          type="checkbox"
          required
          checked={ok}
          onChange={(e) => setOk(e.target.checked)}
        />
        {c.confirm}
      </label>
      <Button type="submit" disabled={!ok} className="h-auto whitespace-normal">
        {label}
      </Button>
    </>
  );
}
function Apply({
  rule,
  binding,
  version,
  send,
}: {
  rule: Rule;
  binding: Binding | null;
  version: Version;
  send: (cmd: Command) => void;
}) {
  const { c } = useRuleCopy();
  const follow = binding?.mode === "follow";
  const [mode, setMode] = useState<Mode | "">("");
  const [date, setDate] = useState(""),
    [km, setKm] = useState(""),
    [hours, setHours] = useState("");
  const d = version.definition;
  return (
    <form
      className="space-y-3"
      onSubmit={(e) => {
        e.preventDefault();
        if (!follow && !mode) return;
        const schedule = {
          nextDueDate: date || null,
          nextDueOdometerKm: km ? Number(km) : null,
          nextDueEngineHours: hours ? Number(hours) : null,
        };
        const target = {
          templateId: version.templateId,
          version: version.version,
        };
        send(
          follow
            ? {
                action: "advance",
                body: {
                  revision: rule.revision,
                  ...target,
                  expectedTemplateVersion: binding.version,
                  schedule,
                },
              }
            : {
                action: "apply",
                body: {
                  revision: rule.revision,
                  selection: { ...target, mode },
                  schedule,
                },
              },
        );
      }}
    >
      <h4 className="font-semibold">
        <bdi>{d.name}</bdi> · {c.version} {version.version}
      </h4>
      <dl className="grid grid-cols-2 gap-2">
        {[
          [c.days, d.intervalDays],
          [c.distance, d.intervalKm],
          [c.runtime, d.intervalEngineHours],
          [c.priority, c[d.priority]],
          [c.blocks, d.blocksOperation ? c.yes : c.no],
        ].map(([k, v]) => (
          <div key={k}>
            <dt>{k}</dt>
            <dd className="font-semibold">{v ?? "—"}</dd>
          </div>
        ))}
      </dl>
      <p>{c.definition}</p>
      <p>{c.schedule}</p>
      {d.intervalDays != null && (
        <label className="block">
          {c.date}
          <input
            type="date"
            className={input}
            value={date}
            onChange={(e) => setDate(e.target.value)}
          />
        </label>
      )}
      {d.intervalKm != null && (
        <label className="block">
          {c.km}
          <input
            type="number"
            min="0"
            step="any"
            className={input}
            value={km}
            onChange={(e) => setKm(e.target.value)}
          />
        </label>
      )}
      {d.intervalEngineHours != null && (
        <label className="block">
          {c.hours}
          <input
            type="number"
            min="0"
            step="any"
            className={input}
            value={hours}
            onChange={(e) => setHours(e.target.value)}
          />
        </label>
      )}
      {!follow && (
        <label className="block">
          {c.mode}
          <select
            aria-label={c.mode}
            className={input}
            required
            value={mode}
            onChange={(e) => setMode(e.target.value as Mode | "")}
          >
            <option value="">{c.choose}</option>
            <option value="copy">{c.copy}</option>
            <option value="follow">{c.follow}</option>
          </select>
        </label>
      )}
      {(follow || mode) && (
        <Confirm
          key={JSON.stringify([mode, date, km, hours])}
          label={follow ? c.advance : c.change}
        />
      )}
    </form>
  );
}

type EditProps = {
  scope: readonly unknown[];
  rule: Rule;
  binding: Binding | null;
  send: (cmd: Command) => void;
};
function Versions({
  source,
  scope,
  rule,
  binding,
  send,
}: EditProps & { source: Source }) {
  const { c } = useRuleCopy();
  const [page, setPage] = useState(1),
    [number, setNumber] = useState(0);
  const query = useQuery({
    ...opts,
    queryKey: [...scope, "versions", source.id, page],
    queryFn: ({ signal }) =>
      get<FleetPage<Version>>(
        "service-templates/" +
          encodeURIComponent(source.id) +
          "/versions?page=" +
          page +
          "&pageSize=20",
        signal,
      ),
  });
  if (query.isFetching) return <FleetLoading />;
  if (!query.isSuccess || query.fetchStatus !== "idle")
    return <p role="alert">{c.sourceMissing}</p>;
  const versions = query.data.items.filter(
    (v) =>
      v.templateId === source.id &&
      Number.isSafeInteger(v.version) &&
      v.version > 0 &&
      (binding?.mode !== "follow" || v.version > (binding.version ?? Infinity)),
  );
  const selected = versions.find((v) => v.version === number);
  return (
    <>
      <p>
        <bdi>{source.currentVersion.definition.name}</bdi>
      </p>
      {versions.length ? (
        <label className="block">
          {c.version}
          <select
            aria-label={c.version}
            className={input}
            value={selected?.version ?? 0}
            onChange={(e) => setNumber(Number(e.target.value))}
          >
            <option value={0}>{c.choose}</option>
            {versions.map((v) => (
              <option value={v.version} key={v.version}>
                {v.version} · {v.definition.name}
              </option>
            ))}
          </select>
        </label>
      ) : (
        <p>{c.noVersion}</p>
      )}
      <FleetPager
        page={page}
        pageSize={query.data.pageSize}
        total={query.data.totalCount}
        onPage={(p) => {
          setPage(p);
          setNumber(0);
        }}
      />
      {selected && (
        <Apply
          key={selected.version}
          rule={rule}
          binding={binding}
          version={selected}
          send={send}
        />
      )}
    </>
  );
}
function Sources(props: EditProps & { owner: string }) {
  const { c } = useRuleCopy();
  const [page, setPage] = useState(1),
    [id, setId] = useState("");
  const q = useQuery({
    ...opts,
    queryKey: [...props.scope, "sources", page],
    queryFn: ({ signal }) =>
      get<FleetPage<Source>>(
        "service-templates?page=" + page + "&pageSize=20",
        signal,
      ),
  });
  if (q.isFetching) return <FleetLoading />;
  if (!q.isSuccess || q.fetchStatus !== "idle")
    return <p role="alert">{c.sourceMissing}</p>;
  const choices = q.data.items.filter(
    (s) =>
      s.id &&
      s.currentVersion.templateId === s.id &&
      (s.unitId === null || s.unitId === props.rule.unitId),
  );
  const selected = choices.find((s) => s.id === id);
  return (
    <>
      {choices.length ? (
        <label className="block">
          {c.source}
          <select
            aria-label={c.source}
            className={input}
            value={selected?.id ?? ""}
            onChange={(e) => setId(e.target.value)}
          >
            <option value="">{c.choose}</option>
            {choices.map((s) => (
              <option key={s.id} value={s.id}>
                {s.currentVersion.definition.name} ·{" "}
                {s.unitId === null ? c.shared : props.owner} · {c.version}{" "}
                {s.currentVersion.version}
              </option>
            ))}
          </select>
        </label>
      ) : (
        <p>{c.empty}</p>
      )}
      <FleetPager
        page={page}
        pageSize={q.data.pageSize}
        total={q.data.totalCount}
        onPage={(p) => {
          setPage(p);
          setId("");
        }}
      />
      {selected && <Versions key={selected.id} {...props} source={selected} />}
    </>
  );
}

function Details({
  record,
  onClose,
  scope,
}: {
  record: FleetRecord;
  onClose: () => void;
  scope: readonly unknown[];
}) {
  const { c, arabic } = useRuleCopy();
  const { tenant, can } = useFleet();
  const client = useQueryClient();
  const path = "maintenance-rules/" + encodeURIComponent(record.id);
  const query = useQuery({
    ...opts,
    queryKey: scope,
    queryFn: async ({ signal }) => {
      const [binding, rule] = await Promise.all([
        get<Binding | null>(path + "/template", signal),
        get<Rule>(path, signal),
      ]);
      if (
        !rule ||
        rule.id !== record.id ||
        rule.vehicleId !== record.vehicleId ||
        rule.revision !== record.revision ||
        !Number.isSafeInteger(rule.revision) ||
        !(rule.unitId === null || rule.unitId) ||
        binding === undefined ||
        (binding !== null &&
          binding.mode !== "copy" &&
          binding.mode !== "follow")
      )
        throw Error();
      return { binding, rule };
    },
  });
  const { binding, rule } = query.data ?? {};
  const units = useQuery({
    ...opts,
    queryKey: [...scope, "units", "View"],
    enabled: !!rule?.unitId,
    queryFn: () => fleetUnits("View"),
  });
  const maintain = useQuery({
    ...opts,
    queryKey: [...scope, "units", "Maintain"],
    enabled: !!rule?.unitId && can("Maintain"),
    queryFn: () => fleetUnits("Maintain"),
  });
  const source = useQuery({
    ...opts,
    queryKey: [...scope, "bound", binding?.templateId, binding?.version],
    enabled: !!binding?.templateId && !!binding.version,
    queryFn: async ({ signal }) => {
      if (!binding?.templateId || !binding.version || !rule) throw Error();
      const base =
        "service-templates/" + encodeURIComponent(binding.templateId);
      const [item, v] = await Promise.all([
        get<Source>(base, signal),
        get<Version>(base + "/versions/" + binding.version, signal),
      ]);
      if (
        item.id !== binding.templateId ||
        item.currentVersion.templateId !== item.id ||
        (item.unitId !== null && item.unitId !== rule.unitId) ||
        v.templateId !== item.id ||
        v.version !== binding.version
      )
        throw Error();
      return { item, v };
    },
  });
  const write = useMutation({
    retry: false,
    networkMode: "always",
    mutationFn: async (cmd: Command) => {
      const updated = await fleetWrite<Rule>(
        path + "/template/" + cmd.action,
        cmd.body,
      );
      if (
        updated?.id !== record.id ||
        updated.revision !== (record.revision ?? 0) + 1
      )
        throw Error();
    },
    onSettled: () => {
      void client.invalidateQueries({ queryKey: ["fleet", tenant] });
    },
    onSuccess: () => {
      toast.success(c.saved);
      onClose();
    },
  });
  if (query.isFetching) return <FleetLoading />;
  if (!query.isSuccess || query.fetchStatus !== "idle" || !rule)
    return <p role="alert">{c.missing}</p>;
  const unit =
    units.isSuccess && units.fetchStatus === "idle"
      ? units.data.find((u) => u.id === rule.unitId)
      : undefined;
  const owner =
    rule.unitId === null
      ? c.shared
      : unit
        ? arabic
          ? unit.arabicName || unit.name
          : unit.name
        : c.unknown;
  const allowed =
    can("Maintain") &&
    (rule.unitId === null ||
      (!!unit &&
        maintain.isSuccess &&
        maintain.fetchStatus === "idle" &&
        maintain.data.some((u) => u.id === rule.unitId)));
  const bound =
    source.isSuccess && source.fetchStatus === "idle" ? source.data : null;
  const props = { scope, rule, binding: binding ?? null, send: write.mutate };
  if (write.isError)
    return (
      <p role="alert">
        {write.error instanceof ApiRequestError && write.error.status === 409
          ? c.conflict
          : c.failed}
      </p>
    );
  return (
    <>
      <p>
        {c.owner} · <bdi>{owner}</bdi> · {c.revision} {rule.revision}
      </p>
      <p>{allowed ? c.manage : c.view}</p>
      <p>{binding ? c.current + " · " + c[binding.mode] : c.none}</p>
      {binding &&
        (bound ? (
          <p>
            {c.source} · <bdi>{bound.v.definition.name}</bdi> · {c.version}{" "}
            {bound.v.version} · {bound.item.unitId === null ? c.shared : owner}
          </p>
        ) : source.isFetching ? (
          <FleetLoading />
        ) : (
          <p role="status">
            {binding.templateId ? c.sourceMissing : c.redacted}
          </p>
        ))}
      <p>{c.history}</p>
      {allowed && (
        <fieldset disabled={write.isPending} className="min-w-0 space-y-3">
          {rule.activeWorkOrderId ? (
            <p>{c.blocked}</p>
          ) : binding?.mode === "follow" ? (
            bound && (
              <>
                <p>{c.same}</p>
                <Versions {...props} source={bound.item} />
              </>
            )
          ) : (
            <Sources {...props} owner={owner} />
          )}
          {binding?.mode === "follow" && (
            <form
              className="space-y-2 border-t pt-3"
              onSubmit={(e) => {
                e.preventDefault();
                write.mutate({
                  action: "detach",
                  body: { revision: rule.revision },
                });
              }}
            >
              <p>{c.confirmDetach}</p>
              <Confirm label={c.detach} />
            </form>
          )}
          {write.isPending && <p role="status">{c.pending}</p>}
        </fieldset>
      )}
    </>
  );
}

export function RuleTemplatePanel({
  record,
  onClose,
}: {
  record: FleetRecord;
  onClose: () => void;
}) {
  const { c } = useRuleCopy(),
    { tenant, can } = useFleet(),
    { user, impersonation } = useAuth();
  const [open, setOpen] = useState(false);
  const id = useId();
  const scope = [
    "fleet",
    tenant,
    "rule-template",
    user?.id,
    impersonation?.actorUserId,
    record.id,
    record.revision,
    can("Maintain"),
  ];
  return (
    <>
      <Button
        type="button"
        variant="outline"
        aria-expanded={open}
        aria-controls={id}
        onClick={() => setOpen(!open)}
      >
        {open ? c.hide : c.show}
      </Button>
      <section
        id={id}
        hidden={!open}
        aria-label={c.title}
        className={
          open
            ? "min-w-0 space-y-3 rounded-xl border p-4 text-sm leading-relaxed [overflow-wrap:anywhere]"
            : ""
        }
      >
        {open && (
          <>
            <h2 className="font-semibold">{c.title}</h2>
            <Details
              key={JSON.stringify(scope)}
              scope={scope}
              record={record}
              onClose={onClose}
            />
          </>
        )}
      </section>
    </>
  );
}
