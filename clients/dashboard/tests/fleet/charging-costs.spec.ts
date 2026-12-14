import { readFile } from "node:fs/promises";
import { expect, test, type Page, type TestInfo } from "@playwright/test";
import { parseCsv } from "../../src/pages/fleet/csv";
import { EMPTY_COST_SUMMARY, setupFleet, VEHICLE } from "../helpers/fleet-mocks";

// Synthetic API responses exercise the browser's authenticated download. Server tests cover rendering the bytes.
const from = "2026-01-02";
const to = "2026-01-17";
const vehicle = {
  vehicleId: VEHICLE.id, code: "Hybrid", registration: "Test, A", unitId: null,
  completedTrips: 0, distanceKm: 0, fuelCost: 4.125, maintenanceCost: 0,
  additionalExpenseCost: 0, totalCost: 4.125, costPerKm: null,
};

async function openReport(page: Page, locale: "ar-OM" | "en-US", summary: object, report: object = {}) {
  // A stale workspace currency must never relabel the server's report amounts.
  await setupFleet(page, { locale, settings: { currency: "USD", distanceUnit: "mi" },
    additionalPermissions: ["Permissions.Reporting.View", "Permissions.Reporting.Export"] });
  await page.route("**/api/v1/fleet/reports?*", route =>
    route.fulfill({ json: { ...EMPTY_COST_SUMMARY, fuelLitres: 18, ...report } }));
  await page.route("**/api/v1/fleet/cost-summary?*", route => {
    const params = new URL(route.request().url()).searchParams;
    return route.fulfill({ json: {
      ...EMPTY_COST_SUMMARY, ...summary, from: params.get("from"), to: params.get("to"),
    } });
  });
  await page.goto("/fleet/reports?culture=" + locale, { waitUntil: "domcontentloaded" });
  await expect(page.locator("#report-from")).toBeVisible({ timeout: 30_000 });
  await page.locator("#report-from").fill(from);
  await page.locator("#report-to").fill(to);
  await page.getByRole("button", { name: locale === "ar-OM" ? "تحديث التقرير" : "Update report" }).click();
}

for (const locale of ["en-US", "ar-OM"] as const) {
  test(`review costs without distance in the applied report currency · ${locale}`, async ({ page }) => {
    const ar = locale === "ar-OM";
    if (ar) await page.setViewportSize({ width: 375, height: 800 });
    await openReport(page, locale, {
      fuelCost: 12.375, totalCost: 12.375, distanceKm: 50, costPerKm: 0.248,
      vehicles: [
        { ...vehicle, code: "Parked" },
        { ...vehicle, vehicleId: "other", code: "Check readings", completedTrips: 1 },
        { ...vehicle, vehicleId: "active", code: "Moving", completedTrips: 1, distanceKm: 50, costPerKm: 0.083 },
        { ...vehicle, vehicleId: "idle", code: "Idle", totalCost: 0, fuelCost: 0 },
      ],
    }, { vehicles: [{ ...vehicle, fuelLitres: 18 }] });
    const trigger = page.locator("summary").filter({ hasText: ar
      ? "مركبات لها تكاليف بلا مسافة مسجّلة" : "Vehicles with costs but no distance" });
    await expect(trigger).toContainText("8.250");
    if (!ar) {
      const summary = page.getByRole("table", { name: "By vehicle", exact: true });
      await expect(summary).toContainText("OMR 4.125");
      await expect(summary).not.toContainText("USD");
    }
    await trigger.press("Enter");
    const review = page.getByRole("list", { name: ar ? /مركبات لها تكاليف/ : /Vehicles with costs/ });
    await expect(review.getByRole("listitem")).toHaveCount(2);
    await expect(review).toContainText("Parked");
    await expect(review).toContainText("Check readings");
    await expect(review).toContainText(ar ? "لا توجد رحلات مكتملة" : "No completed trips");
    await expect(review).toContainText(ar ? "راجع قراءتي العدّاد" : "Check departure");
    await page.locator("#report-to").fill("2026-01-18");
    await expect(trigger).toHaveCount(0);
  });
}

async function download(page: Page, info: TestInfo) {
  const request = page.waitForRequest("**/api/v1/reports/fleet-costs/export/csv");
  const pending = page.waitForEvent("download");
  await page.getByRole("group", { name: "Export cost breakdown" }).getByRole("button", { name: "Export report as CSV" }).click();
  const sent = await request;
  expect(sent.method()).toBe("POST");
  expect(sent.postDataJSON()).toEqual({ from, to });
  expect(sent.headers().authorization).toMatch(/^Bearer /);
  const file = await pending;
  expect(file.suggestedFilename()).toBe(`fleet-costs-${from}-${to}.csv`);
  const path = info.outputPath(file.suggestedFilename());
  await file.saveAs(path);
  const text = await readFile(path, "utf8");
  expect(text.startsWith("\uFEFF")).toBe(true);
  return parseCsv(text);
}

test("mixed costs retain report currency, dates, kWh precision and missing distance in the downloaded CSV", async ({ page }, info) => {
  await openReport(page, "en-US", {
    fuelCost: 4.125, chargingEnergyKwh: 13.375, chargingCost: 2.25, totalCost: 6.375,
    vehicles: [
      { ...vehicle, chargingEnergyKwh: 10.125, chargingCost: 2.25, totalCost: 6.375 },
      { ...vehicle, vehicleId: "ev", code: "EV", registration: "Test B", fuelCost: 0,
        chargingEnergyKwh: 3.25, chargingCost: 0, totalCost: 0 },
    ],
  });
  const table = page.getByRole("table", { name: "Costs by vehicle" });
  await expect(table).toContainText("OMR 4.125");
  await expect(table).toContainText("OMR 2.250");
  await expect(table).toContainText("OMR 6.375");
  await expect(table).toContainText("10.125");
  await expect(page.getByText("13.375", { exact: true })).toBeVisible();
  await expect(table).toContainText("No recorded distance");
  const fixture = [["Vehicle code", "Registration / plate", "Workspace currency", "Distance (km)", "Fuel cost",
    "Maintenance cost", "Additional expenses", "Total cost", "Cost per km", "Charging energy (kWh)", "Charging cost", "From date", "To date"],
    ["Hybrid", "Test, A", "OMR", "0", "4.125", "0", "0", "6.375", "", "10.125", "2.25", from, to],
    ["EV", "Test B", "OMR", "0", "0", "0", "0", "0", "", "3.25", "0", from, to]];
  const csv = "\uFEFF" + fixture.map(row => row.map(value => `"${value}"`).join(",")).join("\r\n");
  await page.route("**/api/v1/reports/fleet-costs/export/csv", route => route.fulfill({
    contentType: "text/csv; charset=utf-8", body: csv,
  }));
  expect(await download(page, info)).toEqual(fixture);
});

test("Arabic legacy report omits unavailable charging columns and downloads XLSX with the applied dates", async ({ page }) => {
  await openReport(page, "ar-OM", { vehicles: [vehicle], fuelCost: 4.125, totalCost: 4.125 });
  const table = page.getByRole("table", { name: "التكاليف حسب المركبة" });
  await expect(table).toBeVisible();
  await expect(table).not.toContainText("الشحن");
  const button = page.getByRole("group", { name: "تصدير تفاصيل التكاليف" })
    .getByRole("button", { name: "تصدير التقرير بصيغة XLSX" });
  await page.locator("#report-to").fill("2026-01-18");
  await expect(button).toBeDisabled();
  await page.locator("#report-to").fill(to);
  const path = "**/api/v1/reports/fleet-costs/export/xlsx";
  await page.route(path, route => route.fulfill({
    contentType: "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", body: "synthetic file fixture",
  }));
  const request = page.waitForRequest(path);
  const file = page.waitForEvent("download");
  await button.click();
  expect((await request).postDataJSON()).toEqual({ from, to });
  expect((await file).suggestedFilename()).toBe(`fleet-costs-${from}-${to}.xlsx`);
});

test("partial charging data stays unavailable and an unexpected PDF response is not downloaded", async ({ page }) => {
  await openReport(page, "en-US", { chargingEnergyKwh: 1, vehicles: [vehicle] });
  await expect(page.getByRole("table", { name: "Costs by vehicle" })).toContainText("Unavailable");
  await page.route("**/api/v1/reports/fleet-costs/export/pdf", route => route.fulfill({ json: { unexpected: true } }));
  await page.getByRole("group", { name: "Export cost breakdown" }).getByRole("button", { name: "Export report as PDF" }).click();
  await expect(page.getByRole("alert")).toContainText("The server did not return a valid report file.");
});
