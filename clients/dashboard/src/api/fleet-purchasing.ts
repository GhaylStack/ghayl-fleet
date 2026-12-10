import { apiFetch } from "@/lib/api-client";
import { fleetWrite, type FleetPage, type FleetResources } from "./fleet";

export type PurchaseOrderStatus = "draft" | "approved" | "cancelled";

export type PurchaseOrderSummary = {
  id: string;
  unitId: string | null;
  supplier: string;
  supplierReference: string | null;
  currency: string;
  status: PurchaseOrderStatus;
  revision: number;
  createdOnUtc: string;
};

export type PurchaseOrderLine = {
  id: string;
  partId: string;
  stockUnit: string;
  orderedQuantity: number;
  netReceivedQuantity: number;
  unitPrice: number;
};

export type PurchaseOrder = {
  order: PurchaseOrderSummary;
  lines: PurchaseOrderLine[];
};

export type PurchaseOperation = {
  id: string;
  requestId: string;
  orderId: string;
  action: string;
  orderRevision: number;
  lineId: string | null;
  stockMovementId: string | null;
  reversedReceiptId: string | null;
  quantity: number | null;
  reason: string | null;
};

export type PurchaseOperationHistory = {
  operation: PurchaseOperation;
  recordedOnUtc: string;
};

export type CreatePurchaseOrder = {
  requestId: string;
  unitId: string | null;
  supplier: string;
  supplierReference: string | null;
  currency: string;
  lines: { partId: string; quantity: number; unitPrice: number }[];
};

type OrderRevision = { requestId: string; revision: number };

export type PurchaseOrderCommand =
  | { action: "approve" | "cancel"; body: OrderRevision }
  | { action: "receipts"; body: OrderRevision & { lineId: string; quantity: number } }
  | {
      action: "receipt-reversals";
      body: OrderRevision & { receiptOperationId: string; quantity: number; reason: string };
    };

export type StockLocation = {
  unitId: string | null;
  location: string | null;
  partCount: number;
  lowStockPartCount: number;
};

const base = "/api/v1/fleet";
const ordersPath = "purchase-orders";
const orderPath = (id: string) => `${ordersPath}/${encodeURIComponent(id)}`;

function paged<T>(
  path: string,
  page: number,
  filters: Record<string, string | boolean | null | undefined> = {},
) {
  const params = new URLSearchParams({ page: String(page), pageSize: "20" });
  for (const [key, value] of Object.entries(filters)) {
    if (value != null && value !== "") params.set(key, String(value));
  }
  return apiFetch<FleetPage<T>>(`${base}/${path}?${params}`);
}

export const fleetPurchaseOrders = (page: number, search: string, status: PurchaseOrderStatus | "") =>
  paged<PurchaseOrderSummary>(ordersPath, page, { search, status });
export const fleetPurchaseOrder = (id: string) =>
  apiFetch<PurchaseOrder>(`${base}/${orderPath(id)}`);
export const fleetPurchaseHistory = (id: string, page: number) =>
  paged<PurchaseOperationHistory>(`${orderPath(id)}/operations`, page);
export const fleetCreatePurchaseOrder = (body: CreatePurchaseOrder) =>
  fleetWrite<PurchaseOperation>(ordersPath, body);
export const fleetPurchaseCommand = (id: string, command: PurchaseOrderCommand) =>
  fleetWrite<PurchaseOperation>(`${orderPath(id)}/${command.action}`, command.body);
export const fleetStockLocations = (page: number, search: string, lowStockOnly: boolean) =>
  paged<StockLocation>("stock-locations", page, { search, lowStockOnly });
export const fleetStockAtLocation = (location: StockLocation, page: number, lowStockOnly: boolean) =>
  paged<FleetResources["parts"]>("stock-locations/parts", page, {
    unitId: location.unitId,
    location: location.location,
    lowStockOnly,
  });
