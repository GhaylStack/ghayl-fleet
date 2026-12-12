import { expect, test, type Page } from "@playwright/test";
import { setupFleet, TRIP, VEHICLE } from "../helpers/fleet-mocks";
import { TEST_USER } from "../helpers/auth-seed";
import { readingKey } from "../../src/lib/trip-drafts";

const trip = { ...TRIP, status: "scheduled", vehicleId: VEHICLE.id };
const key = readingKey(TEST_USER.tenant, TEST_USER.sub, TRIP.id, "start");
const action = (page: Page) => page.getByRole("button", { name: "Start", exact: true });
const draft = (page: Page) => page.evaluate((k) => sessionStorage.getItem(k), key);

async function start(page: Page) {
  const state = await setupFleet(page, { collections: { trips: [trip] } });
  await page.goto("/fleet/trips?culture=en-US");
  await action(page).click();
  const dialog = page.getByRole("dialog");
  return { state, dialog, meter: dialog.getByLabel("Odometer (km)") };
}

test("offline draft survives reopening, sends only after confirmation and clears after success", async ({ page, context }) => {
  const { dialog, meter } = await start(page);
  const writes: unknown[] = [];
  await page.route("**/api/v1/fleet/trips/" + TRIP.id + "/start", (route) => {
    writes.push(route.request().postDataJSON());
    return route.fulfill({ json: { ...trip, status: "in-progress", revision: 3 } });
  });
  await context.setOffline(true);
  await meter.fill("10500");
  await dialog.getByRole("button", { name: "Save reading in tab" }).click();
  await expect(dialog).toContainText("Draft saved in this tab");
  const confirm = dialog.getByRole("button", { name: "Confirm action" });
  await expect(confirm).toBeDisabled();
  await dialog.getByRole("button", { name: "Cancel", exact: true }).click();
  await action(page).click();
  await expect(meter).toHaveValue("");
  await dialog.getByRole("button", { name: "Use saved reading" }).click();
  await expect(meter).toHaveValue("10500");
  await context.setOffline(false);
  await expect(confirm).toBeEnabled();
  expect(writes).toEqual([]);
  await confirm.click();
  await expect(dialog).toHaveCount(0);
  expect(writes).toEqual([{ revision: trip.revision, odometerKm: 10500 }]);
  expect(await draft(page)).toBeNull();
});

test("changed trip revision prevents using the earlier reading", async ({ page }) => {
  const { state, dialog, meter } = await start(page);
  await meter.fill("10100");
  await dialog.getByRole("button", { name: "Save reading in tab" }).click();
  state.collections.trips = [{ ...trip, revision: 9 }];
  await page.reload();
  await action(page).click();
  await expect(dialog).toContainText("The draft expired");
  await expect(dialog.getByRole("button", { name: "Use saved reading" })).toHaveCount(0);
  await dialog.getByRole("button", { name: "Discard draft" }).click();
  expect(await draft(page)).toBeNull();
});

test("draft is isolated by tenant, user, trip and stage", async ({ page }) => {
  const { dialog } = await start(page);
  await page.evaluate(({ trip, keys }) => {
    for (const k of keys) sessionStorage.setItem(k, JSON.stringify({
      revision: trip.revision, vehicle: trip.vehicleId, unit: "km", value: 98765, saved: Date.now(),
    }));
  }, { trip, keys: [
    readingKey("other", TEST_USER.sub, trip.id, "start"),
    readingKey(TEST_USER.tenant, "other", trip.id, "start"),
    readingKey(TEST_USER.tenant, TEST_USER.sub, "other", "start"),
    readingKey(TEST_USER.tenant, TEST_USER.sub, trip.id, "complete"),
  ] });
  await page.reload();
  await action(page).click();
  await expect(dialog.getByRole("button", { name: "Save reading in tab" })).toBeVisible();
  await expect(dialog).not.toContainText("Draft saved");
  await expect(dialog.getByRole("button", { name: "Use saved reading" })).toHaveCount(0);
});

test("server conflict keeps the draft for review", async ({ page }) => {
  const { dialog, meter } = await start(page);
  await meter.fill("12000");
  await dialog.getByRole("button", { name: "Save reading in tab" }).click();
  await page.route("**/api/v1/fleet/trips/" + TRIP.id + "/start", route =>
    route.fulfill({ status: 409, json: {} }));
  await dialog.getByRole("button", { name: "Confirm action" }).click();
  await expect(dialog.getByRole("alert")).toContainText("Refresh and review");
  expect(await draft(page)).toContain("12000");
});

test("explicit one-shot location can be copied, never included in a draft or request", async ({ page, context }) => {
  await context.grantPermissions(["geolocation"]);
  await page.addInitScript(() => {
    let value = "";
    Object.defineProperty(navigator, "clipboard", { value: {
      writeText: async (text: string) => { value = text; },
      readText: async () => value,
    } });
  });
  await context.setGeolocation({ latitude: 23.612345, longitude: 58.561234, accuracy: 12 });
  const { dialog, meter } = await start(page);
  await expect(dialog).not.toContainText("23.612345");
  await dialog.getByRole("button", { name: "Get location once" }).click();
  await expect(dialog).toContainText("23.612345, 58.561234");
  await dialog.getByRole("button", { name: "Copy checkpoint" }).click();
  await expect(dialog).toContainText("Checkpoint copied");
  expect(await page.evaluate(() => navigator.clipboard.readText())).toContain("23.612345, 58.561234 ±12 m");
  await meter.fill("10200");
  await dialog.getByRole("button", { name: "Save reading in tab" }).click();
  expect(await draft(page)).not.toContain("23.612345");
  await dialog.getByRole("button", { name: "Clear location" }).click();
  await expect(dialog).not.toContainText("23.612345");
  await dialog.getByRole("button", { name: "Get location once" }).click();
  await expect(dialog).toContainText("23.612345");
  let request;
  await page.route("**/api/v1/fleet/trips/" + TRIP.id + "/start", route => {
    request = route.request().postDataJSON();
    return route.fulfill({ json: trip });
  });
  await dialog.getByRole("button", { name: "Confirm action" }).click();
  await expect(dialog).toHaveCount(0);
  expect(request).toEqual({ revision: trip.revision, odometerKm: 10200 });
});

test("Arabic mobile return shows the distance and excludes notes from the draft", async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 780 });
  await setupFleet(page, { locale: "ar-OM", collections: {
    trips: [{ ...trip, status: "in-progress", startOdometerKm: 10000 }],
  } });
  await page.goto("/fleet/trips?culture=ar-OM");
  await page.getByRole("button", { name: "إكمال", exact: true }).click();
  const dialog = page.getByRole("dialog");
  await dialog.getByRole("spinbutton").fill("10025");
  await expect(dialog).toContainText("المسافة منذ الانطلاق · 25 كم");
  await dialog.locator("textarea").fill("private note");
  await dialog.getByRole("button", { name: "حفظ القراءة في التبويب" }).click();
  await expect(dialog).toContainText("مسوّدة محفوظة");
  expect(await page.evaluate(() => JSON.stringify(sessionStorage))).not.toContain("private note");
  expect(await dialog.evaluate(el => el.scrollWidth <= el.clientWidth + 1)).toBe(true);
});

test("blocked location does not prevent odometer submission", async ({ page }) => {
  await page.addInitScript(() => {
    Object.defineProperty(navigator, "geolocation", { value: {
      getCurrentPosition: (_ok: unknown, deny: (error: { code: number }) => void) => deny({ code: 1 }),
    } });
  });
  const { dialog, meter } = await start(page);
  await dialog.getByRole("button", { name: "Get location once" }).click();
  await expect(dialog).toContainText("Location permission was denied");
  await meter.fill("10400");
  await expect(dialog.getByRole("button", { name: "Confirm action" })).toBeEnabled();
});

test("expired readings cannot be replayed", async ({ page }) => {
  const { dialog, meter } = await start(page);
  await meter.fill("10400");
  await dialog.getByRole("button", { name: "Save reading in tab" }).click();
  await page.evaluate(k => {
    const saved = JSON.parse(sessionStorage.getItem(k)!);
    saved.saved -= 86_400_001;
    sessionStorage.setItem(k, JSON.stringify(saved));
  }, key);
  await dialog.getByRole("button", { name: "Cancel", exact: true }).click();
  await action(page).click();
  await expect(dialog).toContainText("The draft expired");
  await expect(dialog.getByRole("button", { name: "Use saved reading" })).toHaveCount(0);
});
