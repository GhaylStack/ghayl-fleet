import { expect, test } from "@playwright/test";
import { setupFleet, VEHICLE } from "../helpers/fleet-mocks";

test("the Arabic calendar uses inclusive UTC dates and checks one selected vehicle", async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 820 });
  await setupFleet(page, { locale: "ar-OM", grants: ["View", "Dispatch"] });
  let calendar = new URLSearchParams();
  let availability = new URLSearchParams();
  await page.route(url => url.pathname === "/api/v1/fleet/trips/calendar", route => {
    calendar = new URL(route.request().url()).searchParams;
    return route.fulfill({ json: { items: [{ id: "3622374b-8314-4968-bfcf-30106086d6d1",
      startUtc: "2026-01-20T08:00:00Z", endUtc: "2026-01-20T10:00:00Z", status: "scheduled" }],
      page: 1, pageSize: 20, totalCount: 1 } });
  });
  await page.route(url => url.pathname === "/api/v1/fleet/trips/availability", route => {
    availability = new URL(route.request().url()).searchParams;
    return route.fulfill({ json: { busy: true } });
  });
  await page.goto("/fleet/trips?culture=ar-OM");
  await page.getByRole("button", { name: "تقويم الحجوزات" }).click();
  await page.getByLabel("تاريخ البداية (UTC)").fill("2026-01-20");
  await page.getByLabel("تاريخ النهاية (UTC)").fill("2026-01-22");
  await expect(page.locator("#fleet-trip-calendar").getByText("مجدولة", { exact: true })).toBeVisible();
  expect(calendar.get("fromUtc")).toBe("2026-01-20T00:00:00.000Z");
  expect(calendar.get("toUtc")).toBe("2026-01-23T00:00:00.000Z");

  await page.getByLabel("التحقق من وقت البداية (UTC)").fill("2026-01-20T08:00");
  await page.getByLabel("التحقق حتى وقت النهاية (UTC)").fill("2026-01-20T09:00");
  await page.locator("#fleet-trip-calendar #fleet-vehicleId").click();
  await page.getByRole("button", { name: /CAR-01/ }).click();
  await page.getByRole("button", { name: "التحقق من الفترة" }).click();
  await expect(page.getByText("يتداخل حجز قائم مع هذه الفترة.")).toBeVisible();
  expect(availability.get("vehicleId")).toBe(VEHICLE.id);
  expect(availability.has("driverId")).toBe(false);
  expect(availability.get("fromUtc")).toBe("2026-01-20T08:00:00.000Z");
  expect(availability.get("toUtc")).toBe("2026-01-20T09:00:00.000Z");
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
});

test("view-only operators can open the calendar and receive no availability control", async ({ page }) => {
  await setupFleet(page, { grants: ["View"] });
  await page.route(url => url.pathname === "/api/v1/fleet/trips/calendar", route =>
    route.fulfill({ json: { items: [], page: 1, pageSize: 20, totalCount: 0 } }));
  await page.goto("/fleet/trips?culture=en-US");
  await page.getByRole("button", { name: "Booking calendar" }).click();
  await expect(page.getByText("No scheduled or active bookings are visible for these dates.")).toBeVisible();
  await expect(page.getByRole("button", { name: "Check interval" })).toHaveCount(0);
});
