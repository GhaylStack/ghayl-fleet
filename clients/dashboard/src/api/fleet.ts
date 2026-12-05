import { apiFetch } from "@/lib/api-client";

export type FleetPage<T> = {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
};
export type Vehicle = {
  id: string;
  code: string;
  registration: string;
  make: string;
  model: string;
  year: number;
  kind: string;
  fuelType: string;
  odometerKm: number;
  engineHours: number;
  technicalStatus: string;
  unitId: string | null;
  ownership: string;
  registrationExpiry: string | null;
  insuranceExpiry: string | null;
  seats: number;
  notes: string | null;
  revision: number;
  createdOnUtc: string;
};
export type Driver = {
  id: string;
  name: string;
  email: string | null;
  phone: string | null;
  licenseNumber: string;
  licenseCategories: string;
  licenseExpiry: string;
  active: boolean;
  unitId: string | null;
  revision: number;
};
export type Trip = {
  id: string;
  reference: string;
  title: string;
  origin: string;
  destination: string;
  startUtc: string;
  endUtc: string;
  vehicleId: string | null;
  driverId: string | null;
  status: string;
  unitId: string | null;
  notes: string | null;
  startOdometerKm: number | null;
  endOdometerKm: number | null;
  revision: number;
};
export type WorkOrder = {
  id: string;
  reference: string;
  vehicleId: string;
  title: string;
  priority: string;
  status: string;
  dueDate: string | null;
  blocksOperation: boolean;
  vendorName: string | null;
  estimatedCost: number;
  actualCost: number;
  notes: string | null;
  revision: number;
  createdOnUtc: string;
  completedOnUtc: string | null;
};
export type InspectionItem = {
  label: string;
  result: string;
  notes?: string | null;
};
export type Inspection = {
  id: string;
  vehicleId: string;
  inspectedOnUtc: string;
  odometerKm: number;
  result: string;
  blocksOperation: boolean;
  notes: string | null;
  items: InspectionItem[];
  workOrderId: string | null;
};
export type FuelEntry = {
  id: string;
  vehicleId: string;
  filledOnUtc: string;
  odometerKm: number;
  litres: number;
  totalCost: number;
  fuelType: string;
  station: string | null;
  fullTank: boolean;
  notes: string | null;
};
export type Part = {
  id: string;
  sku: string;
  name: string;
  unit: string;
  quantity: number;
  reorderPoint: number;
  unitCost: number;
  location: string | null;
  unitId: string | null;
  revision: number;
};
export type StockMovement = {
  id: string;
  partId: string;
  type: string;
  quantity: number;
  unitCost: number;
  workOrderId: string | null;
  reason: string;
  createdOnUtc: string;
};
export type ServicePlan = {
  id: string;
  vehicleId: string;
  name: string;
  dueDate: string | null;
  dueOdometerKm: number | null;
  dueEngineHours: number | null;
  completed: boolean;
  revision: number;
};
export type Assignment = {
  id: string;
  vehicleId: string;
  beneficiaryUnitId: string;
  startUtc: string;
  endUtc: string;
  purpose: string | null;
  returnedOnUtc: string | null;
  revision: number;
};
export type Activity = {
  id: string;
  entityType: string;
  entityId: string;
  action: string;
  summary: string;
  createdOnUtc: string;
};
export type FleetSettings = {
  mode: string;
  currency: string;
  timeZone: string;
  distanceUnit: string;
  volumeUnit: string;
  requireTripApproval: boolean;
  requireDriverAssignment: boolean;
  dueSoonDays: number;
  workspaceName: string;
  revision: number;
};
export type FleetAlert = {
  kind: string;
  severity: string;
  title: string;
  entityId: string;
  entityType: string;
  dueDate: string | null;
};
export type FleetSummary = {
  totalVehicles: number;
  readyVehicles: number;
  availableVehicles: number;
  activeTrips: number;
  pendingTrips: number;
  openWorkOrders: number;
  overdueServices: number;
  lowStockParts: number;
  fuelCostThisMonth: number;
  maintenanceCostThisMonth: number;
  readinessPercent: number;
  currency: string;
  alerts: FleetAlert[];
  recentActivity: Activity[];
};
export type VehicleCost = {
  vehicleId: string;
  code: string;
  registration: string;
  distanceKm: number;
  fuelLitres: number;
  fuelCost: number;
  maintenanceCost: number;
};
export type FleetReport = {
  from: string;
  to: string;
  currency: string;
  completedTrips: number;
  distanceKm: number;
  fuelLitres: number;
  fuelCost: number;
  maintenanceCost: number;
  vehicles: VehicleCost[];
};
export type FleetImportResult = {
  valid: boolean;
  imported: boolean;
  count: number;
  errors: { row: number; message: string }[];
};
export type FleetResources = {
  vehicles: Vehicle;
  drivers: Driver;
  trips: Trip;
  "work-orders": WorkOrder;
  inspections: Inspection;
  "fuel-entries": FuelEntry;
  parts: Part;
  "service-plans": ServicePlan;
  assignments: Assignment;
  activity: Activity;
};
export type Resource = keyof FleetResources;
export type FleetRecord = { id: string; revision?: number } & Record<
  string,
  unknown
>;
export type FleetListParams = {
  page?: number;
  pageSize?: number;
  search?: string;
  vehicleId?: string;
  status?: string;
  technicalStatus?: string;
  permission?: string;
};
const base = "/api/v1/fleet";
export function fleetList<K extends Resource>(
  resource: K,
  params: FleetListParams = {},
) {
  const query = new URLSearchParams();
  Object.entries(params).forEach(([key, value]) => {
    if (value !== undefined && value !== "") query.set(key, String(value));
  });
  return apiFetch<FleetPage<FleetResources[K]>>(`${base}/${resource}?${query}`);
}
export const fleetVehicle = (id: string) =>
  apiFetch<Vehicle>(`${base}/vehicles/${encodeURIComponent(id)}`);
export type FleetUnit = { id: string; name: string; arabicName: string | null };
export const fleetUnits = (permission: string) =>
  apiFetch<FleetUnit[]>(
    `${base}/units?${new URLSearchParams({ permission: `Permissions.Fleet.${permission}` })}`,
  );
export const fleetSummary = () => apiFetch<FleetSummary>(`${base}/summary`);
export const fleetSettings = () => apiFetch<FleetSettings>(`${base}/settings`);
export const fleetReport = (from: string, to: string) =>
  apiFetch<FleetReport>(`${base}/reports?${new URLSearchParams({ from, to })}`);
export const fleetMovements = (id: string, page = 1) =>
  apiFetch<FleetPage<StockMovement>>(
    `${base}/parts/${encodeURIComponent(id)}/movements?page=${page}&pageSize=20`,
  );
export const fleetWrite = <T = FleetRecord>(
  path: string,
  body: object,
  method: "POST" | "PUT" = "POST",
) => apiFetch<T>(`${base}/${path}`, { method, body: JSON.stringify(body) });
export const fleetExport = () =>
  apiFetch<Blob>(`${base}/exports/vehicles.csv`, { responseType: "blob" });
export const fleetImport = (vehicles: object[], validateOnly: boolean) =>
  fleetWrite<FleetImportResult>("vehicles/import", { vehicles, validateOnly });
