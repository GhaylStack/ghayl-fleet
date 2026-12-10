import type { Page } from "@playwright/test";
import { seedAuthedSession, TEST_USER } from "./auth-seed";
import {
  DEFAULT_PROFILE,
  installShellMocks,
  SHELL_PERMISSIONS,
} from "./shell-mocks";
import { mockJsonResponse } from "./api-mocks";
export const SETTINGS = {
  mode: "team",
  currency: "OMR",
  timeZone: "Asia/Muscat",
  distanceUnit: "km",
  volumeUnit: "litre",
  requireTripApproval: false,
  requireDriverAssignment: false,
  dueSoonDays: 30,
  workspaceName: "Test Fleet",
  revision: 1,
};
export const VEHICLE = {
  id: "10000000-0000-0000-0000-000000000001",
  code: "CAR-01",
  registration: "1234 AB",
  make: "Toyota",
  model: "Corolla",
  year: 2025,
  kind: "car",
  fuelType: "petrol",
  odometerKm: 10000,
  engineHours: 0,
  technicalStatus: "ready",
  unitId: null,
  ownership: "owned",
  registrationExpiry: "2027-01-31",
  insuranceExpiry: "2027-02-28",
  seats: 5,
  notes: null,
  revision: 3,
  createdOnUtc: "2026-01-01T00:00:00Z",
};
export const TRIP = {
  id: "20000000-0000-0000-0000-000000000001",
  reference: "TR-001",
  title: "Site visit",
  origin: "Muscat",
  destination: "Nizwa",
  startUtc: "2026-12-08T04:00:00Z",
  endUtc: "2026-12-08T12:00:00Z",
  vehicleId: null,
  driverId: null,
  status: "approved",
  unitId: null,
  notes: null,
  startOdometerKm: null,
  endOdometerKm: null,
  revision: 2,
};
export const EMPTY_SUMMARY = {
  totalVehicles: 0,
  readyVehicles: 0,
  availableVehicles: 0,
  activeTrips: 0,
  pendingTrips: 0,
  openWorkOrders: 0,
  overdueServices: 0,
  lowStockParts: 0,
  fuelCostThisMonth: 0,
  maintenanceCostThisMonth: 0,
  readinessPercent: 0,
  currency: "OMR",
  alerts: [],
  recentActivity: [],
};
export const EMPTY_COST_SUMMARY = {
  from: "2026-12-01",
  to: "2026-12-05",
  currency: "OMR",
  completedTrips: 0,
  distanceKm: 0,
  fuelCost: 0,
  maintenanceCost: 0,
  additionalExpenseCost: 0,
  totalCost: 0,
  costPerKm: null,
  categories: [],
  vehicles: [],
};
export async function installFleetMocks(
  page: Page,
  options: {
    grants?: string[];
    settings?: Partial<typeof SETTINGS>;
    collections?: Record<string, object[]>;
    locale?: string;
    additionalPermissions?: string[];
  } = {},
) {
  await mockJsonResponse(page, "**/api/v1/identity/permissions", [
    ...SHELL_PERMISSIONS,
    ...(options.additionalPermissions ?? []),
    ...(
      options.grants ?? [
        "View",
        "Manage",
        "Dispatch",
        "Maintain",
        "Approve",
        "Settings",
      ]
    ).map((value) => `Permissions.Fleet.${value}`),
  ]);
  await mockJsonResponse(page, "**/api/v1/identity/profile", {
    ...DEFAULT_PROFILE,
    locale: options.locale ?? "en-US",
  });
  const settings = { ...SETTINGS, ...options.settings };
  const collections: Record<string, object[]> = {
    vehicles: [VEHICLE],
    ...options.collections,
  };
  await page.route("**/api/v1/fleet/**", async (route) => {
    const url = new URL(route.request().url());
    const path = url.pathname.split("/fleet/")[1];
    if (route.request().method() !== "GET") {
      await route.fallback();
      return;
    }
    const body =
      path === "units"
        ? []
        : path === "settings"
          ? settings
          : path === "cost-summary"
            ? EMPTY_COST_SUMMARY
          : path === "summary"
            ? EMPTY_SUMMARY
            : path === `vehicles/${VEHICLE.id}`
              ? VEHICLE
              : {
                  items: collections[path] ?? [],
                  totalCount: collections[path]?.length ?? 0,
                  page: Number(url.searchParams.get("page") ?? 1),
                  pageSize: Number(url.searchParams.get("pageSize") ?? 20),
                };
    await route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify(body),
    });
  });
  return { collections, settings };
}

export async function setupFleet(
  page: Page,
  options: Parameters<typeof installFleetMocks>[1] = {},
) {
  await seedAuthedSession(page, TEST_USER);
  await installShellMocks(page);
  return installFleetMocks(page, options);
}
