import { useDeferredValue, useState, type FormEvent } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import { fleetMovements } from "@/api/fleet";
import {
  fleetChangeTires,
  fleetRegisterTire,
  fleetTireSearch,
  type FleetTire,
  type FleetTireChange,
  type FleetTireRegistration,
} from "@/api/fleet-tires";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { ApiRequestError } from "@/lib/api-client";
import { useFleet } from "./context";
import { useFleetError, useFleetFormat } from "./hooks";
import type { TireCopy } from "./tire-copy";
import { FleetError, FleetFields, FleetLoading, FleetPager } from "./ui";

const controlClass = "grid gap-1.5 text-sm font-medium";

export function TireLookup({ copy, viewer, value, onSelect, unmountedOnly = false, unitId, disabled = false }: {
  copy: TireCopy;
  viewer: string;
  value: FleetTire | null;
  onSelect: (tire: FleetTire | null) => void;
  unmountedOnly?: boolean;
  unitId?: string | null;
  disabled?: boolean;
}) {
  const { tenant } = useFleet();
  const [search, setSearch] = useState("");
  const [page, setPage] = useState(1);
  const applied = useDeferredValue(search.trim());
  const results = useQuery({
    queryKey: ["fleet", tenant, "tires", viewer, "lookup", page, applied, unmountedOnly],
    queryFn: () => fleetTireSearch(applied, page, unmountedOnly),
    enabled: applied.length > 0 && applied === search.trim(),
  });
  const data = applied === search.trim() && applied ? results.data : undefined;
  const candidates = data?.items.filter(tire => unitId === undefined || tire.unitId === unitId) ?? [];
  return (
    <div className="space-y-2">
      <label className={controlClass}>{copy.search}
        <Input value={search} maxLength={100} disabled={disabled} onChange={event => {
          setSearch(event.target.value); setPage(1); onSelect(null);
        }} />
      </label>
      {results.isFetching && <FleetLoading />}
      {results.isError && <FleetError error={results.error} />}
      {data && <>
        {candidates.length ? (
          <label className={controlClass}>{unmountedOnly ? copy.unmounted : copy.serial}
            <select className="fleet-input" value={value?.id ?? ""} disabled={disabled}
              onChange={event => onSelect(candidates.find(tire => tire.id === event.target.value) ?? null)}>
              <option value="">{copy.choose}</option>
              {candidates.map(tire => <option key={tire.id} value={tire.id}>{tire.serialNumber}</option>)}
            </select>
          </label>
        ) : <p className="text-sm text-muted-foreground">{copy.noMatches}</p>}
        {data.totalCount > data.pageSize && !disabled &&
          <FleetPager page={page} total={data.totalCount} pageSize={data.pageSize}
            onPage={next => { setPage(next); onSelect(null); }} />}
      </>}
    </div>
  );
}

function requiresRefresh(error: unknown) {
  if (!error) return false;
  return !(error instanceof ApiRequestError) || error.status === 409 || error.status === 408 || error.status >= 500;
}

export function RegisterTireDialog({ copy, viewer, unitId, onClose }: {
  copy: TireCopy;
  viewer: string;
  unitId: string | null;
  onClose: () => void;
}) {
  const { tenant } = useFleet();
  const client = useQueryClient();
  const describe = useFleetError();
  const [serialNumber, setSerial] = useState("");
  const [source, setSource] = useState<"external" | "stock">("external");
  const [externalReference, setExternalReference] = useState("");
  const [stockIssueId, setStockIssueId] = useState("");
  const mutation = useMutation({
    mutationFn: fleetRegisterTire,
    retry: false,
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: ["fleet", tenant, "tires"] });
      toast.success(copy.registered);
      onClose();
    },
  });
  const submit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (!serialNumber.trim() || mutation.isPending || requiresRefresh(mutation.error)) return;
    const common = { unitId, serialNumber: serialNumber.trim() };
    const body: FleetTireRegistration = source === "stock"
      ? { ...common, stockIssueId }
      : { ...common, externalReference: externalReference.trim() };
    if (!body.stockIssueId && !body.externalReference) return;
    mutation.mutate(body);
  };
  return (
    <Dialog open onOpenChange={open => { if (!open && !mutation.isPending) onClose(); }}>
      <DialogContent className="max-h-[calc(100dvh-2rem)] overflow-y-auto sm:max-w-xl">
        <DialogHeader>
          <DialogTitle>{copy.register}</DialogTitle>
          <DialogDescription>{copy.registerDescription}</DialogDescription>
        </DialogHeader>
        <form className="space-y-4 px-6 pb-6" onSubmit={submit}>
          <fieldset className="space-y-3" disabled={mutation.isPending || requiresRefresh(mutation.error)}>
            <label className={controlClass}>{copy.serial}
              <Input required maxLength={100} value={serialNumber} onChange={event => setSerial(event.target.value)} />
            </label>
            <label className={controlClass}>{copy.source}
              <select className="fleet-input" value={source} onChange={event => {
                setSource(event.target.value === "stock" ? "stock" : "external");
                setStockIssueId("");
              }}>
                <option value="external">{copy.external}</option>
                <option value="stock">{copy.stock}</option>
              </select>
            </label>
            {source === "external" ? <label className={controlClass}>{copy.externalReference}
              <Input required maxLength={200} value={externalReference} onChange={event => setExternalReference(event.target.value)} />
            </label> : <StockIssuePicker copy={copy} viewer={viewer} value={stockIssueId} onSelect={setStockIssueId} />}
          </fieldset>
          {mutation.isError && <div role="alert" className="space-y-1 text-sm">
            <p>{describe(mutation.error)}</p>
            {requiresRefresh(mutation.error) && <p>{copy.checkRegistry}</p>}
          </div>}
          <Button type="submit" disabled={mutation.isPending || requiresRefresh(mutation.error) || !serialNumber.trim() ||
            (source === "stock" ? !stockIssueId : !externalReference.trim())}>{copy.confirm}</Button>
        </form>
      </DialogContent>
    </Dialog>
  );
}

function StockIssuePicker({ copy, viewer, value, onSelect }: {
  copy: TireCopy;
  viewer: string;
  value: string;
  onSelect: (id: string) => void;
}) {
  const { tenant } = useFleet();
  const format = useFleetFormat();
  const [partId, setPartId] = useState("");
  const [page, setPage] = useState(1);
  const movements = useQuery({
    queryKey: ["fleet", tenant, "tires", viewer, "issues", partId, page],
    queryFn: () => fleetMovements(partId, page),
    enabled: Boolean(partId),
  });
  const options = movements.data?.items.filter(movement => movement.type === "issue" && movement.quantity === 1) ?? [];
  return (
    <div className="space-y-2">
      <FleetFields fields={[{ name: "partId", type: "part" }]} values={{ partId }} scopePermission="Maintain"
        onChange={(_, selected) => { setPartId(String(selected)); onSelect(""); setPage(1); }} />
      {partId && movements.isPending && <FleetLoading />}
      {movements.isError && <FleetError error={movements.error} />}
      {movements.data && <>
        {options.length > 0 ? <label className={controlClass}>{copy.chooseIssue}
          <select className="fleet-input" value={value} onChange={event => onSelect(event.target.value)}>
            <option value="">—</option>
            {options.map(issue => <option key={issue.id} value={issue.id}>
              {format.date(issue.createdOnUtc, true)} · {issue.reason} · {issue.id.slice(0, 8)}
            </option>)}
          </select>
        </label> : <p className="text-sm text-muted-foreground">{copy.noIssues}</p>}
        {movements.data.totalCount > movements.data.pageSize &&
          <FleetPager page={page} pageSize={movements.data.pageSize} total={movements.data.totalCount}
            onPage={next => { setPage(next); onSelect(""); }} />}
      </>}
    </div>
  );
}

export type TireFitmentAction = { kind: "install" } | { kind: "rotate" | "swap" | "remove"; tire: FleetTire };

export function TireFitmentDialog({ copy, viewer, vehicleId, unitId, workOrderId, action, mounted, onClose }: {
  copy: TireCopy;
  viewer: string;
  vehicleId: string;
  unitId: string | null;
  workOrderId?: string;
  action: TireFitmentAction;
  mounted: FleetTire[];
  onClose: () => void;
}) {
  const { tenant } = useFleet();
  const client = useQueryClient();
  const describe = useFleetError();
  const [selected, setSelected] = useState<FleetTire | null>(null);
  const [position, setPosition] = useState("");
  const primary = action.kind === "install" ? selected : action.tire;
  const partners = primary ? mounted.filter(tire => tire.id !== primary.id && tire.unitId === unitId) : [];
  const mutation = useMutation({
    mutationFn: (changes: FleetTireChange[]) => fleetChangeTires(vehicleId, changes, workOrderId),
    retry: false,
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: ["fleet", tenant, "tires"] });
      toast.success(copy.changed);
      onClose();
    },
  });
  const normalized = position.trim().toUpperCase();
  const entersPosition = action.kind === "install" || action.kind === "rotate";
  const canSubmit = Boolean(primary) && (entersPosition
    ? /^[A-Z0-9][A-Z0-9-]{0,31}$/.test(normalized) && normalized !== primary?.activePosition
    : action.kind === "remove" || Boolean(primary?.activePosition && selected?.activePosition));
  const refreshRequired = requiresRefresh(mutation.error);
  const blocked = mutation.isPending || refreshRequired;
  const description = {
    install: copy.unmounted, rotate: copy.positionHint, swap: copy.swapWith, remove: copy.confirmRemoval,
  }[action.kind];

  const submit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (!primary || blocked || !canSubmit) return;
    const changes: FleetTireChange[] = [{
      tireId: primary.id, revision: primary.revision,
      position: entersPosition ? normalized : action.kind === "swap" ? selected?.activePosition ?? null : null,
    }];
    if (action.kind === "swap" && selected) {
      changes.push({ tireId: selected.id, revision: selected.revision, position: primary.activePosition });
    }
    mutation.mutate(changes);
  };

  return (
    <Dialog open onOpenChange={open => { if (!open && !mutation.isPending) onClose(); }}>
      <DialogContent className="max-h-[calc(100dvh-2rem)] overflow-y-auto">
        <DialogHeader>
          <DialogTitle>{copy[action.kind]}</DialogTitle>
          <DialogDescription>{description}</DialogDescription>
        </DialogHeader>
        <form className="space-y-4 px-6 pb-6" onSubmit={submit}>
          {action.kind === "install" ? (
            <TireLookup copy={copy} viewer={viewer} value={selected} onSelect={setSelected} unmountedOnly unitId={unitId} disabled={blocked} />
          ) : <p className="break-words text-sm"><bdi>{action.tire.serialNumber} · {action.tire.activePosition}</bdi></p>}
          {entersPosition && <label className={controlClass}>{copy.position}
            <Input maxLength={32} value={position} disabled={blocked} onChange={event => setPosition(event.target.value)} />
            {action.kind === "install" && <span className="text-xs font-normal text-muted-foreground">{copy.positionHint}</span>}
          </label>}
          {action.kind === "swap" && <label className={controlClass}>{copy.swapWith}
            <select className="fleet-input" value={selected?.id ?? ""} disabled={blocked}
              onChange={event => setSelected(partners.find(tire => tire.id === event.target.value) ?? null)}>
              <option value="">{copy.choose}</option>
              {partners.map(tire => <option key={tire.id} value={tire.id}>{tire.serialNumber} · {tire.activePosition}</option>)}
            </select>
          </label>}
          {mutation.isError && <div className="space-y-2 text-sm" role="alert">
            <p>{describe(mutation.error)}</p>
            {refreshRequired && <>
              <p>{copy.refreshRequired}</p>
              <Button type="button" variant="outline" onClick={async () => {
                await client.invalidateQueries({ queryKey: ["fleet", tenant, "tires"] });
                onClose();
              }}>{copy.refresh}</Button>
            </>}
          </div>}
          <Button type="submit" disabled={blocked || !canSubmit}>{copy.confirm}</Button>
        </form>
      </DialogContent>
    </Dialog>
  );
}
