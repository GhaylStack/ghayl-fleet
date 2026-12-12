import { expect, test } from "@playwright/test";
import { readFile } from "node:fs/promises";
import { EMPTY_COST_SUMMARY, setupFleet, VEHICLE } from "../helpers/fleet-mocks";

for (const locale of ["en-US", "ar-OM"] as const) {
  test(`separate depreciation assumptions in ${locale}`, async ({ page }, info) => {
    const ar = locale === "ar-OM";
    await page.setViewportSize({ width: ar ? 390 : 1200, height: 880 });
    await setupFleet(page, { locale, settings: { currency: "USD" },
      additionalPermissions: ["Permissions.Reporting.View", "Permissions.Reporting.Export"] });
    await page.route("**/api/v1/fleet/reports?*", route => route.fulfill({ json: EMPTY_COST_SUMMARY }));
    await page.route("**/api/v1/fleet/cost-summary?*", route => route.fulfill({ json: {
      ...EMPTY_COST_SUMMARY, currency: "OMR", from: "2024-02-29", to: "2024-02-29",
      totalCost: 120, additionalExpenseCost: 120, vehicles: [{
        vehicleId: VEHICLE.id, code: "Demo", registration: "Sample", unitId: null,
        completedTrips: 0, distanceKm: 0, fuelCost: 0, maintenanceCost: 0,
        additionalExpenseCost: 120, totalCost: 120, costPerKm: null,
      }],
    } }));
    await page.goto("/fleet/reports?culture=" + locale);
    const title = page.getByText(ar ? "تقدير إهلاك المركبة" : "Estimate vehicle depreciation", { exact: true });
    await title.click();
    const panel = page.locator("details").filter({ has: title });
    await panel.getByRole("combobox").selectOption(VEHICLE.id);
    await expect(panel).toContainText("OMR 120");
    const basis = panel.getByLabel(ar ? /القيمة الأولية/ : /Initial value/);
    await basis.fill(ar ? "١٠٫١٢٥" : "10.125");
    await panel.getByLabel(ar ? /القيمة المتبقية/ : /Expected residual/).fill("0");
    await panel.locator("input[type=date]").first().fill("2024-02-28");
    await panel.locator("input[type=date]").last().fill("2024-03-01");
    const calculate = panel.getByRole("button", { name: ar ? "احسب التقدير" : "Calculate estimate" });
    await calculate.click();
    await expect(panel.locator("article")).toContainText("OMR 3.375");
    await basis.fill("0");
    await calculate.click();
    await expect(panel.locator("article")).toHaveCount(2);
    await expect(panel.locator("article").first()).toContainText("OMR 0");
    await expect(panel.locator("article").last()).toContainText("OMR 3.375");
    expect(await panel.evaluate(node => node.scrollWidth <= node.clientWidth + 1)).toBe(true);
    if (!ar) {
      // The server renders the CSV. Local estimates must not change the ledger or export parameters.
      const costs = page.getByRole("table", { name: "Costs by vehicle" });
      await expect(costs).toContainText("OMR 120");
      await expect(costs).not.toContainText("3.375");
      const endpoint = "**/api/v1/reports/fleet-costs/export/csv";
      await page.route(endpoint, route => route.fulfill({
        contentType: "text/csv; charset=utf-8",
        body: "\uFEFFVehicle code,Workspace currency,Total cost\r\nDemo,OMR,120\r\n",
      }));
      const request = page.waitForRequest(endpoint);
      const pending = page.waitForEvent("download");
      await page.getByRole("group", { name: "Export cost breakdown" })
        .getByRole("button", { name: "Export report as CSV" }).click();
      const sent = await request;
      expect(sent.method()).toBe("POST");
      expect(sent.postDataJSON()).toEqual({ from: "2024-02-29", to: "2024-02-29" });
      const path = info.outputPath("costs.csv");
      await (await pending).saveAs(path);
      const csv = await readFile(path, "utf8");
      expect(csv).toContain("120");
      expect(csv).not.toContain("3.375");
      expect(csv).not.toContain("10.125");
    }
    await title.click();
    await expect(basis).toHaveCount(0);
    await title.click();
    await panel.getByRole("combobox").selectOption(VEHICLE.id);
    await expect(basis).toHaveValue("");
    await expect(panel.locator("article")).toHaveCount(0);
  });
}
