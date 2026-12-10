import { useDeferredValue, useState, type FormEvent } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import { fleetList, fleetUnits, type Part } from "@/api/fleet";
import {
  fleetCreatePurchaseOrder,
  fleetPurchaseCommand,
  type CreatePurchaseOrder,
  type PurchaseOperation,
  type PurchaseOrderCommand,
} from "@/api/fleet-purchasing";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { ApiRequestError } from "@/lib/api-client";
import { useFleet } from "./context";
import { useFleetError } from "./hooks";
import type { PurchasingCopy } from "./purchasing-copy";
import { FleetError, FleetLoading, FleetPager } from "./ui";

export type PurchaseAction =
  | { kind: "approve" }
  | { kind: "cancel" }
  | { kind: "receipts"; lineId: string; remaining: number }
  | { kind: "receipt-reversals"; receipt: PurchaseOperation };

const labelClass = "grid gap-1.5 text-sm font-medium";
const selectClass = "h-9 w-full rounded-md border border-input bg-background px-3 text-sm";

function usePurchaseWrite<T>(
  write: (command: T) => Promise<PurchaseOperation>,
  copy: PurchasingCopy,
  saved: (result: PurchaseOperation) => void,
) {
  const { tenant } = useFleet();
  const client = useQueryClient();
  const refresh = () => client.invalidateQueries({ queryKey: ["fleet", tenant] });
  const mutation = useMutation({
    mutationFn: write,
    retry: false,
    onSuccess: async result => {
      await refresh();
      toast.success(copy.saved);
      saved(result);
    },
  });
  const status = mutation.error instanceof ApiRequestError ? mutation.error.status : null;
  const uncertain = mutation.isError && (status == null || status === 408 || status === 429 || status >= 500);
  return { mutation, uncertain, conflict: status === 409, refresh };
}

function PurchaseWriteFeedback<T>({ state, copy, close }: {
  state: ReturnType<typeof usePurchaseWrite<T>>;
  copy: PurchasingCopy;
  close: () => void;
}) {
  const { mutation, uncertain, conflict, refresh } = state;
  const attempted = mutation.variables;
  const [reviewing, setReviewing] = useState(false);
  const describe = useFleetError();
  if (!mutation.error) return null;
  return (
    <div className="space-y-2 text-sm">
      <p role="alert">{uncertain ? copy.unresolved : describe(mutation.error)}</p>
      {conflict && <p>{copy.conflict}</p>}
      {uncertain && attempted !== undefined &&
        <Button type="button" size="sm" onClick={() => mutation.mutate(attempted)}>{copy.retry}</Button>}
      {conflict && <Button type="button" size="sm" disabled={reviewing} onClick={async () => {
        setReviewing(true);
        await refresh();
        close();
      }}>{copy.review}</Button>}
    </div>
  );
}

export function PurchaseOrderActions({ id, revision, action, copy, onClose }: {
  id: string;
  revision: number;
  action: PurchaseAction;
  copy: PurchasingCopy;
  onClose: () => void;
}) {
  const [confirmedRevision] = useState(revision);
  const [quantity, setQuantity] = useState("");
  const [reason, setReason] = useState("");
  const [invalid, setInvalid] = useState(false);
  const write = usePurchaseWrite<PurchaseOrderCommand>(command => fleetPurchaseCommand(id, command), copy, onClose);
  const blocked = write.mutation.isPending || write.uncertain || write.conflict;
  const title = {
    approve: copy.approve,
    cancel: copy.cancelOrder,
    receipts: copy.receive,
    "receipt-reversals": copy.reverse,
  }[action.kind];
  const limit = action.kind === "receipts"
    ? action.remaining
    : action.kind === "receipt-reversals" ? action.receipt.quantity : null;

  const submit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (blocked) return;
    const body = { requestId: crypto.randomUUID(), revision: confirmedRevision };
    if (action.kind === "approve" || action.kind === "cancel") {
      write.mutation.mutate({ action: action.kind, body });
      return;
    }
    const amount = Number(quantity);
    if (!Number.isFinite(amount) || amount <= 0 || limit == null || amount > limit ||
      (action.kind === "receipt-reversals" && !reason.trim())) {
      setInvalid(true);
      return;
    }
    const command: PurchaseOrderCommand = action.kind === "receipts"
      ? { action: action.kind, body: { ...body, lineId: action.lineId, quantity: amount } }
      : { action: action.kind, body: { ...body, receiptOperationId: action.receipt.id, quantity: amount, reason: reason.trim() } };
    write.mutation.mutate(command);
  };

  return (
    <Dialog open onOpenChange={open => { if (!open && !write.mutation.isPending && !write.uncertain) onClose(); }}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
          <DialogDescription>{copy.revision} {confirmedRevision}</DialogDescription>
        </DialogHeader>
        <form onSubmit={submit} className="space-y-4 px-6 pb-6">
          {limit !== null && <label className={labelClass}>{copy.quantity}
            <Input type="number" step="0.001" min="0.001" max={limit} required value={quantity} disabled={blocked}
              onChange={event => { setQuantity(event.target.value); setInvalid(false); }} />
          </label>}
          {action.kind === "receipt-reversals" && <label className={labelClass}>{copy.reason}
            <Input required maxLength={500} disabled={blocked} value={reason}
              onChange={event => { setReason(event.target.value); setInvalid(false); }} />
          </label>}
          {invalid && <p role="alert" className="text-sm">{copy.invalid}</p>}
          <PurchaseWriteFeedback state={write} copy={copy} close={onClose} />
          <Button type="submit" disabled={blocked}>{copy.confirm}</Button>
        </form>
      </DialogContent>
    </Dialog>
  );
}

type DraftLine = { part: Part; quantity: string; unitPrice: string };

export function PurchaseOrderCreate({ copy, onClose, onSaved }: {
  copy: PurchasingCopy;
  onClose: () => void;
  onSaved: (id: string) => void;
}) {
  const { i18n } = useTranslation();
  const { tenant, settings } = useFleet();
  const [unitId, setUnitId] = useState("");
  const [supplier, setSupplier] = useState("");
  const [reference, setReference] = useState("");
  const [search, setSearch] = useState("");
  const [partsPage, setPartsPage] = useState(1);
  const [partId, setPartId] = useState("");
  const [lines, setLines] = useState<DraftLine[]>([]);
  const [invalid, setInvalid] = useState(false);
  const appliedSearch = useDeferredValue(search.trim());
  const units = useQuery({ queryKey: ["fleet", tenant, "units", "Maintain"], queryFn: () => fleetUnits("Maintain") });
  const parts = useQuery({
    queryKey: ["fleet", tenant, "purchase-parts", partsPage, appliedSearch],
    queryFn: () => fleetList("parts", { page: partsPage, pageSize: 20, search: appliedSearch, permission: "Permissions.Fleet.Maintain" }),
    enabled: appliedSearch.length > 0 && search.trim() === appliedSearch,
  });
  const candidates = (search.trim() === appliedSearch ? parts.data?.items ?? [] : []).filter(part =>
    part.unitId === (unitId || null) && !lines.some(line => line.part.id === part.id));
  const write = usePurchaseWrite(fleetCreatePurchaseOrder, copy, result => onSaved(result.orderId));
  const blocked = write.mutation.isPending || write.uncertain || write.conflict;

  const submit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (blocked) return;
    const request: CreatePurchaseOrder = {
      requestId: crypto.randomUUID(),
      unitId: unitId || null,
      supplier: supplier.trim(),
      supplierReference: reference.trim() || null,
      currency: settings.currency,
      lines: lines.map(line => ({
        partId: line.part.id,
        quantity: Number(line.quantity),
        unitPrice: Number(line.unitPrice),
      })),
    };
    if (!request.supplier || request.lines.length === 0 ||
      request.lines.some(line => !Number.isFinite(line.quantity) || line.quantity <= 0 ||
        !Number.isFinite(line.unitPrice) || line.unitPrice < 0)) {
      setInvalid(true);
      return;
    }
    write.mutation.mutate(request);
  };

  return (
    <Dialog open onOpenChange={open => { if (!open && !write.mutation.isPending && !write.uncertain) onClose(); }}>
      <DialogContent className="max-h-[calc(100dvh-2rem)] overflow-y-auto sm:max-w-2xl">
        <DialogHeader>
          <DialogTitle>{copy.addOrder}</DialogTitle>
          <DialogDescription>{copy.addOrderGuide}</DialogDescription>
        </DialogHeader>
        <form onSubmit={submit} className="space-y-4 px-6 pb-6">
          <fieldset disabled={blocked} className="space-y-4">
            <div className="grid gap-3 sm:grid-cols-2">
              <label className={labelClass}>{copy.supplier}
                <Input required maxLength={200} value={supplier} onChange={event => setSupplier(event.target.value)} />
              </label>
              <label className={labelClass}>{copy.reference}
                <Input maxLength={200} value={reference} onChange={event => setReference(event.target.value)} />
              </label>
              <label className={labelClass}>{copy.unit}
                <select className={selectClass} value={unitId} disabled={lines.length > 0} onChange={event => {
                  setUnitId(event.target.value); setPartId(""); setSearch(""); setPartsPage(1);
                }}>
                  <option value="">{copy.noUnit}</option>
                  {units.data?.map(unit => <option key={unit.id} value={unit.id}>
                    {i18n.language.startsWith("ar") ? unit.arabicName ?? unit.name : unit.name}
                  </option>)}
                </select>
              </label>
              <label className={labelClass}>{copy.currency}
                <Input value={settings.currency} readOnly />
              </label>
            </div>
            {units.isError && <FleetError error={units.error} />}
            <div className="grid items-end gap-2 sm:grid-cols-[1fr_1fr_auto]">
              <label className={labelClass}>{copy.searchParts}
                <Input value={search} onChange={event => { setSearch(event.target.value); setPartId(""); setPartsPage(1); }} />
              </label>
              <label className={labelClass}>{copy.part}
                <select className={selectClass} value={partId} onChange={event => setPartId(event.target.value)}>
                  <option value="">—</option>
                  {candidates.map(part => <option key={part.id} value={part.id}>{part.name} · {part.sku}</option>)}
                </select>
              </label>
              <Button type="button" variant="outline" size="sm" disabled={!partId || lines.length >= 100} onClick={() => {
                const part = candidates.find(candidate => candidate.id === partId);
                if (!part) return;
                setLines(current => [...current, { part, quantity: "1", unitPrice: String(part.unitCost) }]);
                setPartId("");
                setInvalid(false);
              }}>{copy.addPart}</Button>
            </div>
            {parts.isError && <FleetError error={parts.error} />}
            {appliedSearch && parts.isFetching && <FleetLoading />}
            {parts.data && parts.data.totalCount > parts.data.pageSize &&
              <FleetPager page={partsPage} pageSize={parts.data.pageSize} total={parts.data.totalCount}
                onPage={next => { setPartsPage(next); setPartId(""); }} />}
            {lines.map(line => (
              <div key={line.part.id} className="space-y-2 rounded-lg border p-3">
                <p className="text-sm font-medium"><bdi>{line.part.name} · {line.part.sku} · {line.part.unit}</bdi></p>
                <div className="grid items-end gap-2 sm:grid-cols-[1fr_1fr_auto]">
                  {(["quantity", "unitPrice"] as const).map(field => <label key={field} className={labelClass}>{copy[field]}
                    <Input type="number" min={field === "quantity" ? 0.001 : 0} step="0.001" max={1_000_000_000}
                      required value={line[field]} onChange={event => {
                      const value = event.target.value;
                      setLines(current => current.map(candidate => candidate.part.id === line.part.id
                        ? { ...candidate, [field]: value } : candidate));
                      setInvalid(false);
                    }} />
                  </label>)}
                  <Button type="button" variant="outline" size="sm"
                    onClick={() => setLines(current => current.filter(candidate => candidate.part.id !== line.part.id))}>
                    {copy.removePart}
                  </Button>
                </div>
              </div>
            ))}
          </fieldset>
          {invalid && <p role="alert" className="text-sm">{copy.invalid}</p>}
          <PurchaseWriteFeedback state={write} copy={copy} close={onClose} />
          <Button type="submit" disabled={blocked}>{copy.confirm}</Button>
        </form>
      </DialogContent>
    </Dialog>
  );
}
