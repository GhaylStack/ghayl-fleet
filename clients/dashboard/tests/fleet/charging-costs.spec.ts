import { readFile } from "node:fs/promises";
import { expect, test, type Page, type TestInfo } from "@playwright/test";
import { parseCsv } from "../../src/pages/fleet/csv";
import { EMPTY_COST_SUMMARY, setupFleet, VEHICLE } from "../helpers/fleet-mocks";

// The browser downloads real CSV bytes. The report responses are synthetic.
const from = "2026-01-02";
const to = "2026-01-17";
const vehicle = {
  vehicleId: VEHICLE.id, code: "Hybrid", registration: "Test, A", unitId: null,
  completedTrips: 0, distanceKm: 0, fuelCost: 4.125, maintenanceCost: 0,
  additionalExpenseCost: 0, totalCost: 4.125, costPerKm: null,
};

async function openReport(page: Page, locale: "ar-OM" | "en-US", summary: object) {
  // A stale workspace currency must never relabel the server's report amounts.
  await setupFleet(page, { locale, settings: { currency: "USD", distanceUnit: "mi" } });
  await page.route("**/api/v1/fleet/reports?*", route =>
    route.fulfill({ json: { ...EMPTY_COST_SUMMARY, fuelLitres: 18 } }));
  await page.route("**/api/v1/fleet/cost-summary?*", route => {
    const params = new URL(route.request().url()).searchParams;
    return route.fulfill({ json: {
      ...EMPTY_COST_SUMMARY, ...summary, from: params.get("from"), to: params.get("to"),
    } });
  });
  await page.goto("/fleet/reports?culture=" + locale);
  await page.locator("#report-from").fill(from);
  await page.locator("#report-to").fill(to);
  await page.getByRole("button", { name: locale === "ar-OM" ? "تحديث التقرير" : "Update report" }).click();
}

async function download(page: Page, info: TestInfo, label: string) {
  const pending = page.waitForEvent("download");
  await page.getByRole("button", { name: label }).click();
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
  const [header, ...rows] = await download(page, info, "Export cost breakdown");
  expect(header.slice(0, 9)).toEqual([
    "Vehicle code", "Registration / plate", "Workspace currency", "Distance (km)", "Fuel cost",
    "Maintenance cost", "Additional expenses", "Total cost", "Cost per km",
  ]);
  expect(header.slice(9)).toEqual(["Charging energy (kWh)", "Charging cost", "From date", "To date"]);
  expect(rows).toEqual([
    ["Hybrid", "Test, A", "OMR", "0", "4.125", "0", "0", "6.375", "", "10.125", "2.25", from, to],
    ["EV", "Test B", "OMR", "0", "0", "0", "0", "0", "", "3.25", "0", from, to],
  ]);
});

test("Arabic legacy report omits unavailable charging columns without inventing zeroes", async ({ page }, info) => {
  await openReport(page, "ar-OM", { vehicles: [vehicle], fuelCost: 4.125, totalCost: 4.125 });
  const table = page.getByRole("table", { name: "التكاليف حسب المركبة" });
  await expect(table).toBeVisible();
  await expect(table).not.toContainText("الشحن");
  const [headers, row] = await download(page, info, "تصدير تفاصيل التكاليف");
  expect(headers).toHaveLength(9);
  expect(headers).toEqual(["رمز المركبة", "التسجيل / اللوحة", "عملة مساحة العمل",
    "المسافة (km)", "تكلفة الوقود", "تكلفة الصيانة", "المصروفات الإضافية", "التكلفة الإجمالية", "التكلفة لكل كم"]);
  expect(row).toEqual(["Hybrid", "Test, A", "OMR", "0", "4.125", "0", "0", "4.125", ""]);
});

test("partial charging data stays unavailable on screen and blank in the file", async ({ page }, info) => {
  await openReport(page, "en-US", { chargingEnergyKwh: 1, vehicles: [vehicle] });
  await expect(page.getByRole("table", { name: "Costs by vehicle" })).toContainText("Unavailable");
  const [headers, row] = await download(page, info, "Export cost breakdown");
  expect(headers.slice(9)).toEqual(["Charging energy (kWh)", "Charging cost", "From date", "To date"]);
  expect(row.slice(9)).toEqual(["", "", from, to]);
});
