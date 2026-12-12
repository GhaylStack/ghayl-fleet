import { expect, test, type Page } from "@playwright/test";
import type { MaintenanceOutlook } from "../../src/pages/fleet/maintenance-outlook-model";
import { setupFleet, VEHICLE } from "../helpers/fleet-mocks";

// Synthetic API responses exercise presentation and isolation only.
const id = "30000000-0000-0000-0000-000000000001";
const rule = {
  id,
  revision: 4,
  vehicleId: VEHICLE.id,
  name: "Studio service",
  enabled: true,
  nextDueDate: "2026-02-01",
  nextDueOdometerKm: 180,
  nextDueEngineHours: 200,
  dueReasons: [],
};
const day = (value: number) => new Date(Date.UTC(2026, 0, value)).toISOString();
const outlook: MaintenanceOutlook = {
  method: "elapsed-distance-v1",
  aiStatus: "unavailable",
  odometerStatus: "estimated",
  evidence: {
    windowStartUtc: day(-80),
    asOfUtc: day(10),
    rule: {
      ruleId: id,
      ruleRevision: 4,
      vehicleId: VEHICLE.id,
      vehicleRevision: 7,
      enabled: true,
      retired: false,
      hasActiveWorkOrder: true,
      nextDueDate: rule.nextDueDate,
      nextDueOdometerKm: 180,
      nextDueEngineHours: 200,
      odometerKm: 160,
      engineHours: 0,
    },
    trips: [
      [2, 3, 0, 50],
      [5, 6, 50, 110],
      [9, 10, 110, 160],
    ].map(([start, end, startKm, endKm], i) => ({
      id: "trip-" + i,
      revision: 1,
      startedOnUtc: day(start),
      completedOnUtc: day(end),
      startKm,
      endKm,
    })),
    maintenance: [
      {
        id: "service-source",
        revision: 2,
        closedOnUtc: day(4),
        completedKm: 50,
      },
    ],
  },
  odometerProjection: {
    firstReadingUtc: day(2),
    lastReadingUtc: day(10),
    observedKm: 160,
    meanKmPerElapsedDay: 20,
    estimatedThresholdUtc: day(11),
  },
};
async function open(
  page: Page,
  locale: "en-US" | "ar-OM",
  reply: () => MaintenanceOutlook | number,
  distanceUnit = "km",
) {
  await setupFleet(page, {
    locale,
    settings: { distanceUnit },
    grants: ["View"],
    collections: { "maintenance-rules": [rule] },
  });
  const methods: string[] = [];
  await page.route(
    "**/api/v1/fleet/maintenance-rules/" + id + "/outlook",
    (route) => {
      methods.push(route.request().method());
      const data = reply();
      return typeof data === "number"
        ? route.fulfill({
            status: data,
            json: { detail: "private server detail" },
          })
        : route.fulfill({ json: data });
    },
  );
  await page.goto("/fleet/maintenance-rules?culture=" + locale);
  await page.getByText(rule.name, { exact: true }).first().click();
  const dialog = page.getByRole("dialog");
  const toggle = dialog.getByRole("button", {
    name: locale === "ar-OM" ? "عرض تقدير الصيانة" : "View maintenance outlook",
  });
  await expect(toggle).toBeVisible();
  expect(methods).toEqual([]);
  await toggle.click();
  return {
    dialog,
    methods,
    panel: dialog.getByRole("region", {
      name: locale === "ar-OM" ? "تقدير الصيانة" : "Maintenance outlook",
    }),
  };
}

test("view-only detail requests evidence on demand, then removes it on denial", async ({
  page,
}) => {
  let denied = false;
  const { panel, methods } = await open(page, "en-US", () =>
    denied ? 403 : outlook,
  );
  await expect(panel.locator('time[datetime="' + day(11) + '"]')).toBeVisible();
  await expect(
    panel.getByText("Average distance per elapsed day").locator("..").getByText("20 km", { exact: true }),
  ).toBeVisible();
  await expect(panel).toContainText("Days remaining · 22");
  await expect(panel).toContainText("Distance remaining · 20 km");
  await expect(panel).toContainText("Engine hours remaining · 200");
  await expect(panel.getByText("180 km", { exact: true })).toBeVisible();
  await expect(
    panel.getByText("This rule has an active work order."),
  ).toBeVisible();
  await expect(panel).toContainText("Asia/Muscat");
  await expect(panel).toContainText("elapsed-distance-v1");
  await panel.locator("summary").click();
  await expect(panel).toContainText("service-source");
  await expect(panel).toContainText("trip-2");
  const beforeRefresh = methods.length;
  denied = true;
  await panel.getByRole("button", { name: "Refresh outlook" }).click();
  await expect(panel.getByRole("alert")).toContainText("unavailable");
  await expect(panel).not.toContainText("service-source");
  await expect(panel).not.toContainText("Distance remaining");
  await expect(panel).not.toContainText("private server detail");
  expect(methods.length).toBeGreaterThan(beforeRefresh);
  expect(new Set(methods)).toEqual(new Set(["GET"]));
});

test("Arabic narrow detail keeps calendar and hours independent when history is limited", async ({
  page,
}) => {
  await page.setViewportSize({ width: 360, height: 760 });
  const response = {
    ...outlook,
    odometerStatus: "coverage-limit",
    odometerProjection: null,
    evidence: {
      ...outlook.evidence,
      trips: Array.from({ length: 257 }, (_, i) => ({
        ...outlook.evidence.trips[0],
        id: "sample-" + i,
      })),
    },
  };
  const { panel, dialog } = await open(page, "ar-OM", () => response);
  await expect(panel.getByRole("status")).toContainText("تجاوز عدد السجلات");
  await expect(panel).toContainText("تاريخ الاستحقاق المسجّل");
  await expect(panel).toContainText("حد ساعات المحرك");
  await expect(panel).toContainText("200");
  await expect(panel).toContainText("256");
  await expect(panel.locator('time[datetime="' + day(11) + '"]')).toHaveCount(
    0,
  );
  await panel.locator("summary").click();
  await expect(panel.locator("li")).toHaveCount(8);
  expect(await panel.evaluate((el) => getComputedStyle(el).direction)).toBe(
    "rtl",
  );
  expect(
    await dialog.evaluate((el) => el.scrollWidth <= el.clientWidth + 1),
  ).toBe(true);
});

test("an open outlook rechecks permission and removes withdrawn evidence", async ({
  page,
}) => {
  await page.clock.install();
  let denied = false;
  const { panel, methods } = await open(page, "en-US", () =>
    denied ? 403 : outlook,
  );
  await expect(panel).toContainText("trip-2");
  const before = methods.length;
  denied = true;
  await page.clock.fastForward(61_000);
  await expect(panel.getByRole("alert")).toBeVisible();
  expect(methods.length).toBeGreaterThan(before);
  await expect(panel).not.toContainText("trip-2");
  await expect(panel).not.toContainText("private server detail");
});

test("offline removes the outlook and reconnect checks permission again", async ({
  page,
  context,
}) => {
  let denied = false;
  const { panel, dialog, methods } = await open(page, "en-US", () =>
    denied ? 403 : outlook,
  );
  await expect(panel).toContainText("trip-2");
  const before = methods.length;
  await context.setOffline(true);
  await expect(panel).toHaveCount(0);
  await expect(dialog).not.toContainText("trip-2");
  denied = true;
  await context.setOffline(false);
  await expect(panel.getByRole("alert")).toBeVisible();
  expect(methods.length).toBeGreaterThan(before);
  await expect(panel).not.toContainText("trip-2");
});

test("a hidden tab drops source readings and verifies access on return", async ({
  page,
}) => {
  let denied = false;
  const { panel, dialog, methods } = await open(page, "en-US", () =>
    denied ? 403 : outlook,
  );
  await expect(panel).toContainText("trip-2");
  const before = methods.length;
  const visibility = (state: "hidden" | "visible") =>
    page.evaluate((value) => {
      Object.defineProperty(document, "visibilityState", {
        configurable: true,
        value,
      });
      document.dispatchEvent(new Event("visibilitychange"));
    }, state);
  await visibility("hidden");
  await expect(panel).toHaveCount(0);
  await expect(dialog).not.toContainText("trip-2");
  denied = true;
  await visibility("visible");
  await expect(panel.getByRole("alert")).toBeVisible();
  expect(methods.length).toBeGreaterThan(before);
  await expect(panel).not.toContainText("trip-2");
});

test("unknown results and stale rule revisions cannot display an estimate", async ({
  page,
}) => {
  let stale = false;
  const { panel } = await open(page, "en-US", () =>
    stale
      ? {
          ...outlook,
          evidence: {
            ...outlook.evidence,
            rule: { ...outlook.evidence.rule, ruleRevision: 5 },
          },
        }
      : { ...outlook, odometerStatus: "future-status" },
  );
  await expect(panel.getByRole("status")).toContainText(
    "could not be determined",
  );
  await expect(panel.locator('time[datetime="' + day(11) + '"]')).toHaveCount(
    0,
  );
  stale = true;
  await panel.getByRole("button", { name: "Refresh outlook" }).click();
  await expect(panel.getByRole("alert")).toContainText("latest rule");
});

test("missing trip readings retain their source type and never show an estimated crossing", async ({
  page,
}) => {
  const { panel } = await open(page, "en-US", () => ({
    ...outlook,
    odometerStatus: "missing-reading",
    odometerProjection: null,
    evidence: {
      ...outlook.evidence,
      trips: [
        { ...outlook.evidence.trips[0], startedOnUtc: null, startKm: null },
        ...outlook.evidence.trips.slice(1),
      ],
    },
  }));
  await expect(panel.getByRole("status")).toContainText("lacks a time");
  await panel.locator("summary").click();
  const first = panel.locator("li").first();
  await expect(first).toContainText("Trip");
  await expect(first).toContainText("Missing reading");
  await expect(panel.locator('time[datetime="' + day(11) + '"]')).toHaveCount(
    0,
  );
});

test("Muscat calendar date and independent readings show limits without a projection", async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 760 });
  const { panel, dialog } = await open(page, "ar-OM", () => ({
    ...outlook,
    odometerStatus: "too-few-trips",
    odometerProjection: null,
    evidence: {
      ...outlook.evidence,
      asOfUtc: "2026-01-31T21:00:00Z",
      trips: [],
      rule: { ...outlook.evidence.rule, odometerKm: 180, engineHours: 204.125 },
    },
  }));
  await expect(panel.getByText("مستحق اليوم")).toBeVisible();
  await expect(panel.getByText("بلغت القراءة الحد")).toBeVisible();
  await expect(panel).toContainText("ساعات المحرك بعد تجاوز الحد · 4.125");
  expect(await dialog.evaluate((el) => el.scrollWidth <= el.clientWidth + 1)).toBe(true);
});

test("overdue readings use workspace miles and suppress unset or inactive triggers", async ({ page }) => {
  let enabled = true;
  const { panel } = await open(page, "en-US", () => ({
    ...outlook,
    odometerProjection: null,
    evidence: {
      ...outlook.evidence,
      rule: {
        ...outlook.evidence.rule,
        enabled,
        odometerKm: 190,
        nextDueDate: "2026-01-08",
        nextDueEngineHours: null,
      },
    },
  }), "mi");
  await expect(panel).toContainText("Distance beyond threshold · 6.214 mi");
  await expect(panel).toContainText("Days overdue · 2");
  await expect(panel).not.toContainText("Engine hours remaining");
  enabled = false;
  await panel.getByRole("button", { name: "Refresh outlook" }).click();
  await expect(panel.getByText("Recorded thresholds")).toBeVisible();
  await expect(panel).not.toContainText("Distance beyond threshold");
  await expect(panel).not.toContainText("Days overdue");
});
