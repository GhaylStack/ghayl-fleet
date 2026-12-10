import { useDeferredValue, useState, type ReactNode } from "react";
import { useQuery } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { fleetUnits } from "@/api/fleet";
import {
  fleetPurchaseHistory,
  fleetPurchaseOrder,
  fleetPurchaseOrders,
  fleetStockAtLocation,
  fleetStockLocations,
  type PurchaseOrderStatus,
  type StockLocation,
} from "@/api/fleet-purchasing";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { useFleet } from "./context";
import { useFleetFormat } from "./hooks";
import { purchasingCopy, type PurchasingCopy } from "./purchasing-copy";
import { PurchaseOrderCreate, PurchaseOrderActions, type PurchaseAction } from "./purchasing-actions";
import { FleetError, FleetLoading, FleetPager } from "./ui";

const statuses = ["draft", "approved", "cancelled"] as const;
const selectClass = "h-9 rounded-md border border-input bg-background px-3 text-sm";
const labelClass = "grid gap-1.5 text-sm font-medium";

export function PurchasingPanel() {
  const { i18n } = useTranslation();
  const copy = purchasingCopy(i18n.language);
  const { tenant } = useFleet();
  const [view, setView] = useState<"orders" | "locations">("orders");
  return (
    <section aria-label={copy.panel} className="space-y-4 rounded-xl border p-4" id="fleet-purchasing">
      <div className="flex flex-wrap gap-2">
        <Button variant={view === "orders" ? "default" : "outline"} size="sm" aria-pressed={view === "orders"}
          onClick={() => setView("orders")}>{copy.orders}</Button>
        <Button variant={view === "locations" ? "default" : "outline"} size="sm" aria-pressed={view === "locations"}
          onClick={() => setView("locations")}>{copy.locations}</Button>
      </div>
      {view === "orders" ? <PurchaseOrders key={tenant} copy={copy} /> : <StockLocations key={tenant} copy={copy} />}
    </section>
  );
}

function useOwnerName(copy: PurchasingCopy) {
  const { tenant } = useFleet();
  const { i18n } = useTranslation();
  const units = useQuery({ queryKey: ["fleet", tenant, "units", "View"], queryFn: () => fleetUnits("View") });
  return (unitId: string | null) => {
    if (!unitId) return copy.noUnit;
    const unit = units.data?.find(candidate => candidate.id === unitId);
    if (!unit) return `${copy.unknownUnit} (${unitId})`;
    return i18n.language.startsWith("ar") ? unit.arabicName ?? unit.name : unit.name;
  };
}

function PurchaseOrders({ copy }: { copy: PurchasingCopy }) {
  const { tenant, can } = useFleet();
  const format = useFleetFormat();
  const owner = useOwnerName(copy);
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState("");
  const [status, setStatus] = useState<PurchaseOrderStatus | "">("");
  const [selected, setSelected] = useState<string | null>(null);
  const [creating, setCreating] = useState(false);
  const appliedSearch = useDeferredValue(search);
  const orders = useQuery({
    queryKey: ["fleet", tenant, "purchase-orders", page, appliedSearch, status],
    queryFn: () => fleetPurchaseOrders(page, appliedSearch, status),
  });

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-end gap-3">
        <label className={labelClass}>{copy.searchOrders}
          <Input value={search} onChange={event => { setSearch(event.target.value); setPage(1); }} />
        </label>
        <label className={labelClass}>{copy.status}
          <select className={selectClass} value={status}
            onChange={event => { setStatus(event.target.value as PurchaseOrderStatus | ""); setPage(1); }}>
            <option value="">{copy.allStatuses}</option>
            {statuses.map(value => <option key={value} value={value}>{copy[value]}</option>)}
          </select>
        </label>
        {can("Maintain") && <Button size="sm" onClick={() => setCreating(true)}>{copy.addOrder}</Button>}
      </div>
      {orders.isPending && <FleetLoading />}
      {orders.isError && <FleetError error={orders.error} />}
      {orders.data && <>
        <PurchasingTable caption={copy.orders} headers={[copy.supplier, copy.reference, copy.unit, copy.status, copy.created]}
          rows={orders.data.items.map(order => ({
            key: order.id,
            cells: [
              <Button variant="link" className="h-auto whitespace-normal p-0 text-start"
                aria-pressed={selected === order.id} onClick={() => setSelected(order.id)}><bdi>{order.supplier}</bdi></Button>,
              <bdi>{order.supplierReference ?? "—"}</bdi>,
              <bdi>{owner(order.unitId)}</bdi>,
              copy[order.status],
              format.date(order.createdOnUtc, true),
            ],
          }))} empty={copy.empty} />
        <FleetPager page={page} pageSize={orders.data.pageSize} total={orders.data.totalCount} onPage={setPage} />
      </>}
      {creating && <PurchaseOrderCreate copy={copy} onClose={() => setCreating(false)}
        onSaved={id => { setSelected(id); setCreating(false); }} />}
      {selected && <PurchaseOrderDetails key={selected} id={selected} copy={copy} />}
    </div>
  );
}

function PurchaseOrderDetails({ id, copy }: { id: string; copy: PurchasingCopy }) {
  const { tenant, can } = useFleet();
  const format = useFleetFormat();
  const [historyPage, setHistoryPage] = useState(1);
  const [action, setAction] = useState<PurchaseAction | null>(null);
  const detail = useQuery({ queryKey: ["fleet", tenant, "purchase-order", id], queryFn: () => fleetPurchaseOrder(id) });
  const history = useQuery({
    queryKey: ["fleet", tenant, "purchase-history", id, historyPage], queryFn: () => fleetPurchaseHistory(id, historyPage),
  });

  if (detail.isPending) return <FleetLoading />;
  if (!detail.data) return <FleetError error={detail.error} />;
  const { order, lines } = detail.data;
  const canApprove = detail.isSuccess && order.status === "draft" && can("Approve");
  const canCancel = detail.isSuccess && order.status !== "cancelled" && can("Approve") &&
    lines.every(line => line.netReceivedQuantity === 0);
  const canReceive = detail.isSuccess && order.status === "approved" && can("Maintain");

  return (
    <section className="space-y-4 rounded-lg border p-4" aria-label={order.supplier}>
      {detail.isError && <FleetError error={detail.error} />}
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div>
          <h3 className="font-semibold"><bdi>{order.supplier}</bdi></h3>
          <p className="text-sm text-muted-foreground">{copy[order.status]} · {copy.revision} {format.number(order.revision)}</p>
        </div>
        {(canApprove || canCancel) && <div className="flex flex-wrap gap-2">
          {canApprove && <Button size="sm" onClick={() => setAction({ kind: "approve" })}>{copy.approve}</Button>}
          {canCancel && <Button size="sm" variant="outline" onClick={() => setAction({ kind: "cancel" })}>{copy.cancelOrder}</Button>}
        </div>}
      </div>
      <PurchasingTable caption={copy.parts}
        headers={[copy.partId, copy.ordered, copy.netReceived, copy.remaining, copy.unitPrice, copy.receive]}
        rows={lines.map(line => {
          const remaining = Number((line.orderedQuantity - line.netReceivedQuantity).toFixed(3));
          return {
            key: line.id,
            cells: [
              <bdi className="break-all">{line.partId}</bdi>,
              <bdi>{format.number(line.orderedQuantity, 3)} {line.stockUnit}</bdi>,
              <bdi>{format.number(line.netReceivedQuantity, 3)} {line.stockUnit}</bdi>,
              <bdi>{format.number(remaining, 3)} {line.stockUnit}</bdi>,
              <bdi>{format.money(line.unitPrice, order.currency)}</bdi>,
              canReceive && remaining > 0 ? <Button size="sm" variant="outline"
                onClick={() => setAction({ kind: "receipts", lineId: line.id, remaining })}>
                {copy.receive}</Button> : null,
            ],
          };
        })} empty={copy.empty} />
      <h4 className="font-medium">{copy.history}</h4>
      {history.isPending && <FleetLoading />}
      {history.isError && <FleetError error={history.error} />}
      {history.data && <>
        <PurchasingTable caption={copy.history} headers={[copy.history, copy.created, copy.quantity, copy.reason, copy.reverse]}
          rows={history.data.items.map(({ operation, recordedOnUtc }) => ({
            key: operation.id,
            cells: [
              operationLabel(copy, operation.action),
              format.date(recordedOnUtc, true),
              operation.quantity == null ? "—" : format.number(operation.quantity, 3),
              operation.reason ? <bdi className="break-words">{operation.reason}</bdi> : "—",
              canReceive && operation.action === "received" && operation.quantity != null &&
                <Button size="sm" variant="outline" onClick={() => setAction({ kind: "receipt-reversals", receipt: operation })}>
                  {copy.reverse}
                </Button>,
            ],
          }))} empty={copy.empty} />
        <FleetPager page={historyPage} pageSize={history.data.pageSize} total={history.data.totalCount} onPage={setHistoryPage} />
      </>}
      {action && <PurchaseOrderActions copy={copy} id={id} revision={order.revision} action={action} onClose={() => setAction(null)} />}
    </section>
  );
}

function operationLabel(copy: PurchasingCopy, value: string) {
  switch (value) {
    case "created": case "approved": case "cancelled": case "received": case "reversed":
      return copy[value];
    default:
      return value;
  }
}

function StockLocations({ copy }: { copy: PurchasingCopy }) {
  const { tenant } = useFleet();
  const format = useFleetFormat();
  const owner = useOwnerName(copy);
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState("");
  const [lowOnly, setLowOnly] = useState(false);
  const [selected, setSelected] = useState<StockLocation | null>(null);
  const appliedSearch = useDeferredValue(search);
  const locations = useQuery({
    queryKey: ["fleet", tenant, "stock-locations", page, appliedSearch, lowOnly],
    queryFn: () => fleetStockLocations(page, appliedSearch, lowOnly),
  });

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-end gap-3">
        <label className={labelClass}>{copy.searchLocations}
          <Input value={search} onChange={event => { setSearch(event.target.value); setPage(1); setSelected(null); }} />
        </label>
        <label className="flex min-h-9 items-center gap-2 text-sm">
          <input type="checkbox" checked={lowOnly}
            onChange={event => { setLowOnly(event.target.checked); setPage(1); setSelected(null); }} />{copy.lowStockOnly}
        </label>
      </div>
      {locations.isPending && <FleetLoading />}
      {locations.isError && <FleetError error={locations.error} />}
      {locations.data && <>
        <PurchasingTable caption={copy.locations} headers={[copy.location, copy.unit, copy.parts, copy.lowStock]}
          rows={locations.data.items.map(location => ({
            key: JSON.stringify([location.unitId, location.location]),
            cells: [
              <Button variant="link" className="h-auto whitespace-normal p-0 text-start"
                aria-pressed={selected?.unitId === location.unitId && selected?.location === location.location}
                onClick={() => setSelected(location)}><bdi>{location.location ?? copy.unspecifiedLocation}</bdi></Button>,
              <bdi>{owner(location.unitId)}</bdi>,
              format.number(location.partCount),
              format.number(location.lowStockPartCount),
            ],
          }))} empty={copy.empty} />
        <FleetPager page={page} pageSize={locations.data.pageSize} total={locations.data.totalCount} onPage={setPage} />
      </>}
      {selected && <StockAtLocation key={JSON.stringify([selected.unitId, selected.location, lowOnly])}
        location={selected} lowOnly={lowOnly} copy={copy} />}
    </div>
  );
}

function StockAtLocation({ location, lowOnly, copy }: { location: StockLocation; lowOnly: boolean; copy: PurchasingCopy }) {
  const { tenant } = useFleet();
  const format = useFleetFormat();
  const [page, setPage] = useState(1);
  const parts = useQuery({
    queryKey: ["fleet", tenant, "stock-at-location", location.unitId, location.location, page, lowOnly],
    queryFn: () => fleetStockAtLocation(location, page, lowOnly),
  });
  if (parts.isPending) return <FleetLoading />;
  if (parts.isError) return <FleetError error={parts.error} />;
  return (
    <div className="space-y-2 rounded-lg border p-4">
      <h3 className="font-semibold"><bdi>{location.location ?? copy.unspecifiedLocation}</bdi></h3>
      <PurchasingTable caption={copy.parts} headers={[copy.part, copy.quantity, copy.reorderPoint]}
        rows={parts.data.items.map(part => ({
          key: part.id,
          cells: [
            <bdi>{part.name} · {part.sku}</bdi>,
            <bdi>{format.number(part.quantity, 3)} {part.unit}</bdi>,
            <bdi>{format.number(part.reorderPoint, 3)} {part.unit}</bdi>,
          ],
        }))} empty={copy.empty} />
      <FleetPager page={page} pageSize={parts.data.pageSize} total={parts.data.totalCount} onPage={setPage} />
    </div>
  );
}

function PurchasingTable({ caption, headers, rows, empty }: {
  caption: string;
  headers: string[];
  rows: { key: string; cells: ReactNode[] }[];
  empty: string;
}) {
  if (!rows.length) return <p className="text-sm text-muted-foreground">{empty}</p>;
  return (
    <div className="fleet-table-wrap">
      <table className="fleet-table">
        <caption className="sr-only">{caption}</caption>
        <thead><tr>{headers.map(header => <th key={header} scope="col">{header}</th>)}</tr></thead>
        <tbody>{rows.map(row => (
          <tr key={row.key}>{row.cells.map((cell, index) => (
            <td key={headers[index]} data-label={headers[index]}>{cell}</td>
          ))}</tr>
        ))}</tbody>
      </table>
    </div>
  );
}
