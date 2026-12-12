import { expect, test } from "@playwright/test";
import { mockJsonResponse } from "../helpers/api-mocks";
import { EMPTY_SUMMARY, setupFleet, VEHICLE } from "../helpers/fleet-mocks";

// These captures render the production React components with explicitly labelled synthetic data.
// They are visual review evidence, not evidence of a live customer deployment or live telemetry.
async function prepare(
  page: import("@playwright/test").Page,
  theme: "dark" | "light",
) {
  await setupFleet(page, {
    locale: "ar-OM",
    settings: { workspaceName: "بيانات توضيحية · أسطول غيل" },
  });
  await page.addInitScript(
    (value) => localStorage.setItem("GhaylFleet.theme", value),
    theme,
  );
  await mockJsonResponse(page, `**/api/v1/fleet/vehicles/${VEHICLE.id}`, {
    ...VEHICLE,
    notes: "بيانات توضيحية للمراجعة البصرية. هذه المركبة ليست سجلًا لعميل فعلي.",
  });
  await mockJsonResponse(page, "**/api/v1/fleet/summary", {
    ...EMPTY_SUMMARY,
    totalVehicles: 12,
    readyVehicles: 9,
    availableVehicles: 7,
    activeTrips: 2,
    pendingTrips: 1,
    openWorkOrders: 3,
    overdueServices: 1,
    lowStockParts: 2,
    fuelCostThisMonth: 215.35,
    maintenanceCostThisMonth: 480,
    readinessPercent: 75,
    alerts: [
      {
        kind: "service",
        severity: "critical",
        title: "VH-004 · صيانة دورية",
        entityId: "service-1",
        entityType: "service-plan",
        dueDate: "2026-12-02",
      },
      {
        kind: "licence",
        severity: "warning",
        title: "سالم المعمري",
        entityId: "driver-1",
        entityType: "driver",
        dueDate: "2026-12-12",
      },
      {
        kind: "stock",
        severity: "warning",
        title: "فلتر زيت المحرك",
        entityId: "part-1",
        entityType: "part",
        dueDate: null,
      },
    ],
    recentActivity: [
      {
        id: "a1",
        entityType: "trip",
        entityId: "t1",
        action: "started",
        summary: "TR-000042",
        createdOnUtc: "2026-12-05T08:20:00Z",
      },
      {
        id: "a2",
        entityType: "inspection",
        entityId: "i1",
        action: "recorded",
        summary: "VH-001",
        createdOnUtc: "2026-12-05T07:55:00Z",
      },
      {
        id: "a3",
        entityType: "work-order",
        entityId: "w1",
        action: "completed",
        summary: "WO-000018",
        createdOnUtc: "2026-12-05T07:30:00Z",
      },
    ],
  });
}
test("Arabic dark overview and vehicle record visual review", async ({
  page,
}, info) => {
  await page.setViewportSize({ width: 1440, height: 1100 });
  await prepare(page, "dark");
  await page.goto("/?culture=ar-OM");
  await expect(
    page.getByRole("heading", { name: "أسطولك في لمحة" }),
  ).toBeVisible();
  await expect(page.getByText("OMR 215.350", { exact: true })).toBeVisible();
  await expect(page.getByText("OMR 480.000", { exact: true })).toBeVisible();
  await page.evaluate(() => document.fonts.ready);
  await page.screenshot({
    path: info.outputPath("overview-ar-dark-synthetic.png"),
    fullPage: true,
    animations: "disabled",
  });
  await page.goto(`/fleet/vehicles/${VEHICLE.id}?culture=ar-OM`);
  await expect(
    page.getByRole("heading", { name: "CAR-01 · 1234 AB" }),
  ).toBeVisible();
  await page.evaluate(() => document.fonts.ready);
  await page.screenshot({
    path: info.outputPath("vehicle-ar-dark-synthetic.png"),
    fullPage: true,
    animations: "disabled",
  });
});
test("Arabic light phone overview visual review", async ({ page }, info) => {
  await page.setViewportSize({ width: 360, height: 800 });
  await prepare(page, "light");
  await page.goto("/?culture=ar-OM");
  await expect(
    page.getByRole("heading", { name: "أسطولك في لمحة" }),
  ).toBeVisible();
  await page.evaluate(() => document.fonts.ready);
  expect(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= window.innerWidth + 1,
    ),
  ).toBe(true);
  await page.screenshot({
    path: info.outputPath("overview-ar-mobile-light-synthetic.png"),
    fullPage: true,
    animations: "disabled",
  });
});
