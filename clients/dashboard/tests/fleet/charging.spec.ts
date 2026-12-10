import { expect, test } from "@playwright/test";
import { setupFleet, VEHICLE } from "../helpers/fleet-mocks";

// Synthetic transport fixtures. These checks do not establish API authorization or persistence.
const event = {
  id: "30000000-0000-0000-0000-000000000001", vehicleId: VEHICLE.id,
  transactionId: "30000000-0000-0000-0000-000000000002", unitId: null,
  startedOnUtc: "2026-01-01T02:00:00Z", endedOnUtc: "2026-01-01T03:00:00Z",
  startOffsetMinutes: 240, endOffsetMinutes: 240, energyKwh: 15.375, totalCost: 0,
  currency: "OMR", location: "Depot", source: "manual", revision: 2,
};

test("Arabic narrow view-only users can read session details and page through history", async ({ page }) => {
  await page.setViewportSize({ width: 375, height: 800 });
  await setupFleet(page, { locale: "ar-OM", grants: ["View"], collections: { "charging-events": [event] } });
  await page.route("**/charging-events/" + event.id, route => route.fulfill({ json: event }));
  await page.route("**/charging-events/*/revisions?*", route => {
    const number = Number(new URL(route.request().url()).searchParams.get("page"));
    return route.fulfill({ json: {
      page: number, pageSize: 12, totalCount: 13,
      items: [{ ...event, eventId: event.id, revision: 3 - number, recordedOnUtc: event.endedOnUtc,
        recordedBy: null, reason: number === 1 ? "تصحيح العداد" : null, location: number === 1 ? "Depot" : "الأصل" }],
    } });
  });
  await page.goto("/fleet/charging?culture=ar-OM");
  await expect(page.getByRole("heading", { name: "جلسات الشحن", level: 1 })).toBeVisible();
  await expect(page.getByRole("button", { name: "تسجيل جلسة" })).toHaveCount(0);
  await expect(page.getByRole("button", { name: "استيراد جلسات الشحن" })).toHaveCount(0);
  await page.getByRole("button", { name: /عرض التفاصيل والسجل/ }).click();
  await expect(page.getByText("تصحيح العداد")).toBeVisible();
  await expect(page.getByRole("button", { name: "تصحيح الجلسة" })).toHaveCount(0);
  await page.getByRole("button", { name: /التالي/ }).click();
  await expect(page.getByText("الأصل", { exact: true })).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
});

test("Arabic charging CSV requires preview and retries the exact confirmed batch", async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 820 });
  await setupFleet(page, { locale: "ar-OM", collections: { vehicles: [{ ...VEHICLE, fuelType: "electric" }] } });
  const previews: unknown[] = [];
  const imports: unknown[] = [];
  await page.route("**/charging-events/import/validate", route => {
    previews.push(route.request().postDataJSON());
    return route.fulfill({ json: { rows: 1, newCount: 1, existingCount: 0 } });
  });
  await page.route("**/charging-events/import", route => {
    imports.push(route.request().postDataJSON());
    if (imports.length === 1) return route.abort("failed");
    return route.fulfill({ json: { rows: 1, newCount: 0, existingCount: 1 } });
  });
  await page.goto("/fleet/charging?culture=ar-OM");
  await page.getByRole("button", { name: "استيراد جلسات الشحن" }).click();
  await page.locator("#fleet-vehicleId").click();
  await page.getByRole("button", { name: /CAR-01/ }).click();
  const csv = "transactionId,start,end,energyKwh,totalCost,location\n" +
    "30000000-0000-0000-0000-000000000002,2026-01-01T06:00:00+04:00,2026-01-01T07:00:00+04:00,15.375,0,Depot";
  await page.getByLabel("ملف الشحن بصيغة CSV").setInputFiles({
    name: "synthetic-charging.csv", mimeType: "text/csv", buffer: Buffer.from(csv),
  });
  const confirm = page.getByRole("button", { name: "تأكيد الاستيراد" });
  await expect(confirm).toHaveCount(0);
  await page.getByRole("button", { name: "التحقق من الدفعة" }).click();
  await expect(confirm).toBeEnabled();
  expect(previews).toHaveLength(1);
  expect(imports).toHaveLength(0);
  await confirm.click();
  await expect(page.getByRole("alert")).toContainText("تعذّر التحقق من نتيجة التأكيد");
  await page.getByRole("button", { name: "إعادة الطلب نفسه" }).click();
  await expect(page.getByRole("status").filter({ hasText: "اكتمل استيراد جلسات الشحن" })).toBeVisible();
  expect(imports).toEqual([previews[0], previews[0]]);
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
});

test("ambiguous create retries the same transaction and stale corrections retain the original revision", async ({ page }) => {
  await setupFleet(page, { collections: { vehicles: [{ ...VEHICLE, fuelType: "electric" }] } });
  const creates: Record<string, unknown>[] = [];
  let correction: Record<string, unknown> | undefined;
  await page.route("**/charging-events", async route => {
    creates.push(route.request().postDataJSON());
    if (creates.length === 1) return route.abort("failed");
    return route.fulfill({ json: { ...event, transactionId: creates[0].transactionId } });
  });
  await page.route("**/charging-events/" + event.id, async route => {
    if (route.request().method() === "GET") return route.fulfill({ json: event });
    correction = route.request().postDataJSON();
    return route.fulfill({ status: 409, json: { status: 409 } });
  });
  await page.goto("/fleet/charging?culture=en-US");
  await page.getByRole("button", { name: "Record a session" }).click();
  await page.locator("#fleet-vehicleId").click();
  await page.getByRole("button", { name: /CAR-01/ }).click();
  await page.locator("#charging-start").fill("2026-01-01 06:00+04:00");
  await page.locator("#charging-end").fill("2026-01-01 07:00+04:00");
  await page.getByLabel("Energy (kWh)").fill("١٥٫٣٧٥");
  await page.getByLabel(/Total cost/).fill("0");
  await page.getByRole("button", { name: "Save", exact: true }).click();
  await page.getByRole("button", { name: "Retry the same request" }).click();
  await expect(page.getByText("Session saved.")).toBeVisible();
  expect(creates).toHaveLength(2);
  expect(creates[0]).toEqual(creates[1]);
  expect(creates[0]).toMatchObject({ vehicleId: VEHICLE.id, transactionId: expect.stringMatching(/^[a-f0-9-]{36}$/),
    energyKwh: 15.375, totalCost: 0, currency: "OMR" });
  await page.getByRole("button", { name: "Correct this session" }).click();
  await expect(page.locator("#charging-start")).toHaveValue("2026-01-01T06:00:00+04:00");
  await page.getByLabel("Energy (kWh)").fill("17.125");
  await page.getByLabel("Reason for correction").fill("Meter reading");
  await page.getByRole("button", { name: "Save", exact: true }).click();
  await expect(page.getByRole("alert").filter({ hasText: "The server rejected" })).toBeVisible();
  expect(correction).toMatchObject({ expectedRevision: 2, energyKwh: 17.125, reason: "Meter reading" });
  await page.getByRole("button", { name: "Reload latest details" }).click();
  await expect(page.getByRole("heading", { name: "Session details" })).toBeVisible();
});

test("list paging and vehicle filtering use server scope and reset the page", async ({ page }) => {
  await setupFleet(page);
  const requests: URLSearchParams[] = [];
  await page.route("**/charging-events?*", route => {
    const params = new URL(route.request().url()).searchParams;
    requests.push(params);
    const number = Number(params.get("page"));
    const filtered = params.has("vehicleId");
    return route.fulfill({ json: {
      page: number, pageSize: 12, totalCount: filtered ? 0 : 13,
      items: filtered ? [] : [{ ...event, location: "Page " + number }],
    } });
  });
  await page.goto("/fleet/charging?culture=en-US");
  await expect(page.getByText("Page 1", { exact: true })).toBeVisible();
  await page.getByRole("button", { name: "Next", exact: true }).click();
  await expect(page.getByText("Page 2", { exact: true })).toBeVisible();
  await page.locator("#fleet-vehicleId").click();
  await page.getByRole("button", { name: /CAR-01/ }).click();
  await expect(page.getByText("No charging sessions are visible in this scope.")).toBeVisible();
  expect(requests.at(-1)?.get("vehicleId")).toBe(VEHICLE.id);
  expect(requests.at(-1)?.get("page")).toBe("1");
});
