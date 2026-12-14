import { matchVehicles } from "../../src/pages/fleet/cost-pairs";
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

const sample = (id: string, cost: number, unitId: string | null = null) => ({
  vehicleId: id, code: id, registration: "Test", unitId, totalCost: cost, fuelCost: cost,
  completedTrips: 0, distanceKm: 0, costPerKm: null, maintenanceCost: 0, additionalExpenseCost: 0,
});

test("vehicle comparison refuses duplicates, missing vehicles and unit moves", () => {
  const a = sample("a", 4.124);
  const b = sample("b", 1);
  for (const [previous, current] of [
    [[a, b], [a]], [[a, b], [b, b]], [[a, a], [a, b]], [[a], [sample("a", 2, "other")]],
    [[a], [b]], [[sample("", 1)], [sample("", 2)]],
  ]) expect(matchVehicles(previous, current)).toBeNull();
  expect(matchVehicles([a, b], [sample("b", 0), sample("a", 4.125)])?.map(p => p.change)).toEqual([-1, 0.001]);
});

for (const locale of ["en-US", "ar-OM"] as const) {
  test("rank vehicle changes by amount and reject stale scope " + locale, async ({ page }) => {
    const ar = locale === "ar-OM";
    await page.setViewportSize({ width: ar ? 360 : 1280, height: 850 });
    await setupFleet(page, { locale, settings: { currency: "USD" }, grants: ["View"] });
    const current = [sample("A", 5.001), sample("B", 0), sample("C", 7), ...["D", "E", "F"].map(id => sample(id, 0))];
    const previous = [sample("B", 7), sample("A", 5), ...current.slice(2)];
    let changed = false;
    await page.route("**/api/v1/fleet/reports?*", route =>
      route.fulfill({ json: { ...EMPTY_COST_SUMMARY, fuelLitres: 18 } }));
    await page.route("**/api/v1/fleet/cost-summary?*", route => {
      const params = new URL(route.request().url()).searchParams;
      const prior = params.get("from") === "2024-02-28";
      const vehicles = prior ? (changed ? [sample("private", 1)] : previous) : current;
      const totalCost = vehicles.reduce((sum, row) => sum + row.totalCost, 0);
      return route.fulfill({ json: { ...EMPTY_COST_SUMMARY, vehicles, totalCost, fuelCost: totalCost,
        from: params.get("from"), to: params.get("to") } });
    });
    await page.goto("/fleet/reports?culture=" + locale, { waitUntil: "domcontentloaded" });
    await page.locator("#report-from").fill("2024-03-01");
    await page.locator("#report-to").fill("2024-03-02");
    await page.getByRole("button", { name: ar ? "تحديث التقرير" : "Update report" }).click();
    const compare = page.getByRole("button", { name: ar ? "المقارنة بالفترة السابقة" : "Compare with the previous period" });
    await compare.click();
    const panel = page.getByRole("region", { name: ar ? "ما الذي تغيّر لكل مركبة؟" : "What changed by vehicle?" });
    const summaries = panel.locator("summary");
    await expect(summaries).toHaveCount(5);
    await expect(summaries.first()).toContainText("B");
    await expect(summaries.first()).toContainText("−");
    await expect(summaries.first()).toContainText("7.000");
    await panel.getByRole("button").click();
    await expect(summaries).toHaveCount(6);
    const filter = panel.getByRole("combobox");
    await filter.selectOption("up");
    await expect(summaries).toHaveCount(1);
    await expect(summaries).toContainText("0.001");
    await summaries.press("Enter");
    await expect(panel.getByRole("table")).toContainText(ar ? /غير متاح/ : /Unavailable/);
    await expect(panel).not.toContainText("USD");
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
    await filter.selectOption("same");
    await expect(summaries).toHaveCount(4);
    await filter.selectOption("down");
    await expect(summaries).toHaveCount(1);
    await page.getByRole("button", { name: ar ? "إخفاء المقارنة" : "Hide comparison" }).click();
    changed = true;
    await compare.click();
    await expect(page.getByText(ar ? /تغيّرت المركبات المتاحة/ : /The visible vehicles/)).toBeVisible();
    await expect(panel).toHaveCount(0);
    await expect(page.locator("body")).not.toContainText("private");
  });
}
