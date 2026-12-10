import { apiFetch } from "@/lib/api-client";
import { fleetWrite, type FleetPage } from "./fleet";

export type FleetTire = {
  id: string;
  unitId: string | null;
  serialNumber: string;
  stockIssueId: string | null;
  externalReference: string | null;
  activeVehicleId: string | null;
  activePosition: string | null;
  revision: number;
};

export type FleetTireEvent = {
  id: string;
  batchId: string;
  tireId: string;
  vehicleId: string;
  unitId: string | null;
  vehicleUnitId: string | null;
  workOrderId: string | null;
  action: "install" | "rotate" | "remove";
  previousPosition: string | null;
  nextPosition: string | null;
  tireRevision: number;
  recordedOnUtc: string;
  recordedBy: string | null;
};

export type FleetTireRegistration = {
  unitId: string | null;
  serialNumber: string;
} & ({ stockIssueId: string; externalReference?: never } | { externalReference: string; stockIssueId?: never });

export type FleetTireChange = { tireId: string; revision: number; position: string | null };

const base = "/api/v1/fleet";

function tirePage<T>(path: string, page: number, filters: Record<string, string> = {}) {
  const query = new URLSearchParams({ page: String(page), pageSize: "20", ...filters });
  return apiFetch<FleetPage<T>>(`${base}/${path}?${query}`);
}

export const fleetMountedTires = (vehicleId: string, page: number) =>
  tirePage<FleetTire>("tires", page, { vehicleId });
export const fleetTireSearch = (search: string, page: number, unmountedOnly: boolean) =>
  tirePage<FleetTire>("tires", page, { search, ...(unmountedOnly ? { status: "unmounted" } : {}) });
export const fleetTireHistory = (tireId: string, page: number) =>
  tirePage<FleetTireEvent>(`tires/${encodeURIComponent(tireId)}/history`, page);
export const fleetRegisterTire = (body: FleetTireRegistration) =>
  fleetWrite<FleetTire>("tires", body);
export const fleetChangeTires = (vehicleId: string, changes: FleetTireChange[], workOrderId?: string) =>
  fleetWrite<FleetTireEvent[]>(`vehicles/${encodeURIComponent(vehicleId)}/tire-fitments`, { changes, workOrderId });
