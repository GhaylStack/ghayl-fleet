import { expect, test } from "@playwright/test";
import { EMPTY_COST_SUMMARY, EMPTY_SUMMARY, setupFleet, VEHICLE } from "../helpers/fleet-mocks";

test("compare equal calendar periods and drill down only within the applied dates", async ({ page }) => {
  await setupFleet(page, { locale: "en-US", grants: ["View"] });
  const from = "2024-03-01";
  const to = "2024-03-02";
  await page.route("**/api/v1/fleet/reports?*", route =>
    route.fulfill({ json: { ...EMPTY_COST_SUMMARY, fuelLitres: 18 } }));
  await page.route("**/api/v1/fleet/cost-summary?*", route => {
    const params = new URL(route.request().url()).searchParams;
    const charge = params.get("from") === from ? 4.25 : 1;
    const amount = { fuelCost: 2, maintenanceCost: 0, additionalExpenseCost: 0, chargingCost: charge,
      totalCost: 2 + charge, completedTrips: 1, chargingEnergyKwh: 12.375, distanceKm: 0, costPerKm: null };
    return route.fulfill({ json: {
      ...EMPTY_COST_SUMMARY, ...amount, from: params.get("from"), to: params.get("to"),
      vehicles: [{ ...amount, vehicleId: VEHICLE.id, code: VEHICLE.code, registration: VEHICLE.registration, unitId: null }],
    } });
  });
  const path = "**/api/v1/fleet/cost-summary/sources";
  await page.route(path, route => route.fulfill({ json: {
    items: route.request().postDataJSON().source === "fuel" ? [] : [{
      id: "synthetic-charging-session", occurredOnUtc: "2024-02-29T20:00:00Z", amount: 4.25, currency: "OMR", energyKwh: 12.375,
    }], hasMore: false,
  } }));
  await page.goto("/fleet/reports?culture=en-US", { waitUntil: "domcontentloaded" });
  await expect(page.locator("#report-from")).toBeVisible({ timeout: 30_000 });
  await page.locator("#report-from").fill(from);
  await page.locator("#report-to").fill(to);
  await page.getByRole("button", { name: "Update report" }).click();
  const previous = page.waitForRequest("**/api/v1/fleet/cost-summary?from=2024-02-28&to=2024-02-29");
  await page.getByRole("button", { name: "Compare with the previous period" }).click();
  await previous;
  const table = page.getByRole("table", { name: "Compare with the previous period" });
  await expect(table).toContainText("OMR 3.250");
  await page.getByRole("button", { name: "View source records" }).click();
  await expect(page.getByText("No entries for these filters.")).toBeVisible();
  const request = page.waitForRequest(path);
  await page.getByRole("combobox", { name: "Cost source" }).selectOption("charging");
  const sent = await request;
  expect(sent.method()).toBe("POST");
  expect(sent.postDataJSON()).toEqual({ from, to, vehicleId: VEHICLE.id, source: "charging", page: 1 });
  const records = page.getByRole("list", { name: "View source records" });
  await expect(records).toContainText("synthetic-charging-session");
  await expect(records).toContainText("12.375 kWh");
  await expect(records).toContainText("OMR 4.250");
  await page.locator("#report-to").fill("2024-03-03");
  await expect(records).toHaveCount(0);
  await expect(table).toHaveCount(0);
});

test("alerts open the scoped record and clear the filter without the driver name entering URLs", async ({ page }) => {
  await setupFleet(page, { locale: "en-US" });
  const id = "30000000-0000-0000-0000-000000000011";
  await page.route("**/api/v1/fleet/summary", route => route.fulfill({ json: {
    ...EMPTY_SUMMARY, totalVehicles: 1,
    alerts: [{ entityType: "driver", entityId: id, kind: "licence", title: "Synthetic driver", severity: "critical" }],
  } }));
  await page.goto("/fleet?culture=en-US", { waitUntil: "domcontentloaded" });
  const link = page.getByRole("link", { name: /Synthetic driver/ });
  await expect(link).toHaveAttribute("href", "/fleet/drivers?alertId=" + id, { timeout: 30_000 });
  const pending = page.waitForRequest("**/api/v1/fleet/drivers?*");
  await link.click();
  expect(new URL((await pending).url()).searchParams.get("alertId")).toBe(id);
  await page.getByRole("button", { name: "Show all records" }).click();
  await expect(page).toHaveURL(/\/fleet\/drivers$/);
});
