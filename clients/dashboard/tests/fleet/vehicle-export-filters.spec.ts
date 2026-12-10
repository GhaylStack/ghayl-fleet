import { readFileSync } from "node:fs";
import { expect, test } from "@playwright/test";
import { setupFleet, VEHICLE } from "../helpers/fleet-mocks";

const cases = [
  { locale: "en-US", search: "Search records…", status: "Status", download: "Export CSV", width: 1024 },
  { locale: "ar-OM", search: "بحث في السجلات…", status: "الحالة", download: "تصدير CSV", width: 390 },
];

for (const labels of cases) {
  test(`vehicle CSV uses the applied list filters in ${labels.locale}`, async ({ page }) => {
    await page.setViewportSize({ width: labels.width, height: 820 });
    await setupFleet(page, { locale: labels.locale });
    const csv = "code,registration\r\nFILTERED-1,1234 AB\r\n";
    let listFilters: [string, string][] = [];
    let exportFilters: [string, string][] = [];
    await page.route(url => url.pathname === "/api/v1/fleet/vehicles" && url.searchParams.has("page"), async route => {
      const query = new URL(route.request().url()).searchParams;
      const matches = query.get("search") === "Needle%" && query.get("technicalStatus") === "maintenance";
      if (matches)
        listFilters = [...query].filter(([key]) => key === "search" || key === "technicalStatus");
      await route.fulfill({
        json: {
          items: matches ? [{ ...VEHICLE, code: "FILTERED-1", technicalStatus: "maintenance" }] : [VEHICLE],
          totalCount: 1,
          page: 1,
          pageSize: 20,
        },
      });
    });
    await page.route(url => url.pathname === "/api/v1/fleet/exports/vehicles.csv", async route => {
      exportFilters = [...new URL(route.request().url()).searchParams];
      await route.fulfill({ contentType: "text/csv; charset=utf-8", body: csv });
    });

    await page.goto(`/fleet/vehicles?culture=${labels.locale}`);
    await page.getByPlaceholder(labels.search).fill("Needle%");
    await page.getByRole("combobox", { name: labels.status, exact: true }).selectOption("maintenance");
    await expect(page.getByRole("button", { name: "FILTERED-1", exact: true })).toBeVisible();
    const downloadButton = page.getByRole("button", { name: labels.download, exact: true });
    await expect(downloadButton).toBeEnabled();
    const downloadEvent = page.waitForEvent("download");
    await downloadButton.click();
    const download = await downloadEvent;

    expect(listFilters).toEqual([["search", "Needle%"], ["technicalStatus", "maintenance"]]);
    expect(exportFilters).toEqual(listFilters);
    expect(download.suggestedFilename()).toBe("fleet-vehicles.csv");
    expect(readFileSync(await download.path(), "utf8")).toBe(csv);
  });
}
