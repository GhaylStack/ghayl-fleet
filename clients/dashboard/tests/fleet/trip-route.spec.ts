import { test, expect } from "@playwright/test";
import { setupFleet, TRIP, VEHICLE } from "../helpers/fleet-mocks";

const scheduled = {
  ...TRIP,
  vehicleId: VEHICLE.id,
  status: "scheduled",
  startUtc: new Date(Date.now() + 3600000).toISOString(),
  endUtc: new Date(Date.now() + 7200000).toISOString(),
};

for (const locale of ["ar-OM", "en-US"]) {
  test("dispatcher estimates a trip and clears coordinates in " + locale, async ({ page }) => {
    const ar = locale === "ar-OM";
    await page.setViewportSize({ width: ar ? 390 : 1240, height: 850 });
    await setupFleet(page, { locale, collections: { trips: [scheduled] } });
    let enabled = false;
    await page.route("**/api/v1/fleet/trips/route-coverage", route =>
      route.fulfill({ json: { enabled, dataset: enabled ? "mutrah-20261209" : null } }),
    );
    let requests = 0;
    await page.route("**/api/v1/fleet/trips/*/route-preview", route => {
      const request = route.request();
      requests++;
      expect(request.method()).toBe("POST");
      expect(request.url()).toMatch(new RegExp("/" + scheduled.id + "/route-preview$"));
      expect(request.postDataJSON()).toEqual({
        tripRevision: scheduled.revision, vehicleId: VEHICLE.id, vehicleRevision: VEHICLE.revision,
        stops: [{ latitude: 23.612, longitude: 58.561 }, { latitude: 23.621, longitude: 58.574 }],
      });
      return route.fulfill({ json: requests === 1 ? {
        status: "ok", profile: "driving", distanceMetres: 2345, durationSeconds: 120,
        attribution: "Synthetic fixture", datasetRevision: "mutrah-20261209",
      } : { status: "no-route" } });
    });
    await page.goto("/fleet/trips?culture=" + locale);
    await page.getByRole("button", { name: ar ? "فتح السجل" : "View record" }).first().click();
    const panel = page.getByRole("region", { name: ar ? "تقدير مسار القيادة" : "Driving estimate" });
    const open = panel.getByRole("button", { name: ar ? "إدخال المحطات" : "Enter stops" });
    const retry = panel.getByRole("button", { name: ar ? "إعادة التحقق" : "Check again" });
    await expect(retry).toBeVisible();
    await expect(open).toHaveCount(0);
    enabled = true;
    await retry.click();
    await open.click();
    const inputs = panel.getByRole("textbox");
    await inputs.nth(0).fill(ar ? "٢٣٫٦١٢" : "23.612");
    await inputs.nth(1).fill("58.561");
    await inputs.nth(2).fill("23.621");
    await inputs.nth(3).fill("59.001");
    const submit = panel.getByRole("button", { name: ar ? "تقدير المسار بهذا الترتيب" : "Estimate in this order" });
    await submit.click();
    const result = panel.getByRole("status");
    await expect(result).toContainText("58.581");
    expect(requests).toBe(0);
    await inputs.nth(3).fill("58.574");
    await submit.click();
    await expect(result).toContainText("Synthetic fixture");
    expect(await panel.evaluate(el => el.scrollWidth <= el.clientWidth + 1)).toBe(true);
    await submit.click();
    await expect(result).toContainText(ar ? "تعذّر العثور" : "No connected");
    await expect(result).not.toContainText("Synthetic fixture");
    await panel.getByRole("button", { name: ar ? "إغلاق ومسح" : "Close and clear" }).click();
    await open.click();
    await expect(inputs.first()).toHaveValue("");
    expect(requests).toBe(2);
  });
}
