import { readFileSync } from "node:fs";
import { expect, test } from "@playwright/test";
import { setupFleet, VEHICLE } from "../helpers/fleet-mocks";

const cases = [
  { locale: "en-US", search: "Search records…", status: "Status", download: "Export CSV", print: "Print vehicles", width: 1440 },
  { locale: "ar-OM", search: "بحث في السجلات…", status: "الحالة", download: "تصدير CSV", print: "طباعة المركبات", width: 390 },
];

for (const labels of cases) {
  test(`vehicle CSV uses the applied list filters in ${labels.locale}`, async ({ page }) => {
    await page.setViewportSize({ width: labels.width, height: 820 });
    await page.addInitScript(() => {
      const reader = Object.getOwnPropertyDescriptor(HTMLIFrameElement.prototype, "contentWindow")?.get;
      Object.defineProperty(HTMLIFrameElement.prototype, "contentWindow", {
        get() {
          const frame = reader?.call(this) as Window | undefined;
          if (frame && this instanceof HTMLIFrameElement && this.title) frame.print = () => {};
          return frame;
        },
      });
    });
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
    const search = page.getByPlaceholder(labels.search);
    const status = page.getByRole("combobox", { name: labels.status, exact: true });
    await search.fill("Needle%");
    await status.selectOption("maintenance");
    await expect(page.getByRole("button", { name: "FILTERED-1", exact: true })).toBeVisible();
    await expect(search).toHaveValue("Needle%");
    const searchBox = await search.boundingBox();
    const statusBox = await status.boundingBox();
    expect(searchBox).not.toBeNull();
    expect(statusBox).not.toBeNull();
    if (!searchBox || !statusBox) throw Error("Vehicle filters must be visible and actionable.");
    expect(searchBox.width).toBeGreaterThan(220);
    if (labels.width < 640) {
      expect(searchBox.y + searchBox.height).toBeLessThanOrEqual(statusBox.y);
    } else {
      expect(searchBox.x + searchBox.width).toBeLessThanOrEqual(statusBox.x);
    }
    const downloadButton = page.getByRole("button", { name: labels.download, exact: true });
    await expect(downloadButton).toBeEnabled();
    const downloadEvent = page.waitForEvent("download");
    await downloadButton.click();
    const download = await downloadEvent;

    expect(listFilters).toEqual([["search", "Needle%"], ["technicalStatus", "maintenance"]]);
    expect(exportFilters).toEqual(listFilters);
    expect(download.suggestedFilename()).toBe("fleet-vehicles.csv");
    expect(readFileSync(await download.path(), "utf8")).toBe(csv);

    exportFilters = [];
    await page.getByRole("button", { name: labels.print, exact: true }).click();
    const print = page.frameLocator(`iframe[title="${labels.print}"]`);
    await expect(print.locator("html")).toHaveAttribute("dir", labels.locale === "ar-OM" ? "rtl" : "ltr");
    await expect(print.locator("tbody tr")).toHaveCount(1);
    await expect(print.locator("tbody td")).toHaveText(["FILTERED-1", "1234 AB"]);
    expect(exportFilters).toEqual(listFilters);
    await page.getByTitle(labels.print).evaluate(element => {
      (element as HTMLIFrameElement).contentWindow?.dispatchEvent(new Event("afterprint"));
    });
    await expect(page.getByTitle(labels.print)).toHaveCount(0);

    if (labels.locale === "ar-OM") {
      await page.setViewportSize({ width: 1440, height: 820 });
      const desktopSearch = await search.boundingBox();
      const desktopStatus = await status.boundingBox();
      if (!desktopSearch || !desktopStatus) throw Error("Arabic vehicle filters must be visible on desktop.");
      expect(desktopSearch.width).toBeGreaterThan(220);
      expect(desktopStatus.x + desktopStatus.width).toBeLessThanOrEqual(desktopSearch.x);
    }
  });
}
