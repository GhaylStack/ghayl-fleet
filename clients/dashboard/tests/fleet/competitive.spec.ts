import { expect, test, type Page } from "@playwright/test";
import { setupFleet, VEHICLE, EMPTY_COST_SUMMARY } from "../helpers/fleet-mocks";
import { TEST_USER } from "../helpers/auth-seed";
import { fleetPreferenceKey } from "../../src/pages/fleet/preferences";

const RULE = {
  id: "rule-1", vehicleId: VEHICLE.id, unitId: null, name: "Engine service",
  enabled: false, intervalDays: null, intervalKm: null, intervalEngineHours: 10,
  nextDueDate: null, nextDueOdometerKm: null, nextDueEngineHours: 0,
  priority: "normal", blocksOperation: false, activeWorkOrderId: "work-1",
  activeWorkOrderReference: "WO-001", generatedCount: 1, dueReasons: ["engine-hours"], revision: 2,
};
const ORDER = {
  id: "work-1", vehicleId: VEHICLE.id, title: "Engine service", reference: "WO-001",
  status: "open", priority: "normal", blocksOperation: false, actualCost: 0,
  estimatedCost: 0, revision: 1,
};
async function submitJson(page: Page, path: string, capture: (body: Record<string, unknown>) => object) {
  await page.route(`**/api/v1/fleet/${path}`, async route => {
    if (route.request().method() === "GET") return route.fallback();
    const body = route.request().postDataJSON() as Record<string, unknown>;
    await route.fulfill({ status: 200, contentType: "application/json", body: JSON.stringify(capture(body)) });
  });
}

test("guided setup saves workspace settings and advances only after a saved vehicle exists", async ({ page }) => {
  const state = await setupFleet(page, { collections: { vehicles: [] } });
  let settingsWrite: Record<string, unknown> | undefined;
  await submitJson(page, "settings", body => {
    settingsWrite = body;
    Object.assign(state.settings, body, { revision: 2 });
    return state.settings;
  });
  await submitJson(page, "vehicles", body => {
    state.collections.vehicles = [{ ...VEHICLE, ...body }];
    return state.collections.vehicles[0];
  });
  await page.goto("/fleet/setup?culture=en-US");
  await page.locator('input[name="fleet-setup-mode"][value="personal"]').check();
  await page.locator("#fleet-workspaceName").fill("Personal acceptance fleet");
  await page.getByRole("button", { name: "Save and continue", exact: true }).click();
  await expect(page.getByRole("heading", { name: "Add the vehicles you manage" })).toBeVisible();
  expect(settingsWrite).toMatchObject({ mode: "personal", workspaceName: "Personal acceptance fleet", revision: 1 });
  await expect(page.getByRole("button", { name: "Continue", exact: true })).toBeDisabled();
  await page.getByRole("button", { name: "Add vehicle", exact: true }).click();
  const dialog = page.getByRole("dialog");
  for (const [key, value] of Object.entries({ code: "WIZ-1", registration: "SETUP-1", make: "Test", model: "Setup", year: "2026" }))
    await dialog.locator(`#fleet-${key}`).fill(value);
  await dialog.getByRole("button", { name: "Save", exact: true }).click();
  await expect(dialog).toHaveCount(0);
  await expect(page.getByText("Vehicles available in your scope: 1", { exact: true })).toBeVisible();
  await page.getByRole("button", { name: "Continue", exact: true }).click();
  await expect(page.getByRole("heading", { name: "Your workspace is ready to use" })).toBeVisible();
  const key = fleetPreferenceKey(TEST_USER.tenant, TEST_USER.sub, "setup")!;
  expect(await page.evaluate(value => JSON.parse(localStorage.getItem(value)!), key)).toMatchObject({ step: 3, saved: true });
  await page.reload();
  await expect(page.getByRole("heading", { name: "Your workspace is ready to use" })).toBeVisible();
});

test("custom CSV columns are reviewed, remembered without row data, and edits invalidate approval", async ({ page }) => {
  await setupFleet(page);
  const calls: Record<string, unknown>[] = [];
  await submitJson(page, "vehicles/import", body => {
    calls.push(body);
    return { valid: true, imported: !body.validateOnly, count: 1, errors: [] };
  });
  const upload = async (code: string) => {
    await page.getByRole("button", { name: "Import vehicles", exact: true }).click();
    await page.locator("#fleet-import-file").setInputFiles({ name: "custom.csv", mimeType: "text/csv",
      buffer: Buffer.from(`ident,tag,maker,series,vintage\n${code},TEST-PLATE,Test,Example,2026\n`) });
  };
  await page.goto("/fleet/vehicles?culture=en-US");
  await upload("SYNTHETIC-PRIVATE-ROW");
  const dialog = page.getByRole("dialog");
  for (const [field, index] of Object.entries({ code: 0, registration: 1, make: 2, model: 3, year: 4 }))
    await dialog.locator(`#fleet-map-${field}`).selectOption(String(index));
  await dialog.locator("#fleet-remember-mapping").check();
  await dialog.getByRole("button", { name: "Validate rows", exact: true }).click();
  await expect(dialog.getByText("Column mapping saved in this browser.", { exact: true })).toBeVisible();
  expect(calls[0]).toMatchObject({ validateOnly: true, vehicles: [{ code: "SYNTHETIC-PRIVATE-ROW", registration: "TEST-PLATE", unitId: null }] });
  const key = fleetPreferenceKey(TEST_USER.tenant, TEST_USER.sub, "vehicle-import-columns")!;
  const saved = await page.evaluate(value => localStorage.getItem(value), key);
  expect(saved).toContain('"headers"');
  expect(saved).not.toContain("SYNTHETIC-PRIVATE-ROW");
  expect(saved).not.toContain("TEST-PLATE");
  await dialog.locator("#fleet-map-registration").selectOption("");
  await expect(dialog.getByRole("button", { name: "Validate rows" })).toBeDisabled();
  await expect(dialog.getByRole("button", { name: "Import 1 vehicles" })).toHaveCount(0);
  await dialog.getByRole("button", { name: "Cancel", exact: true }).click();
  await upload("SECOND-ROW");
  await expect(page.getByText("Your saved mapping was applied.", { exact: true })).toBeVisible();
  await expect(page.locator("#fleet-map-registration")).toHaveValue("1");
  expect(calls).toHaveLength(1);
});

test("maintenance intervals and explicit first thresholds use canonical distance", async ({ page }) => {
  await setupFleet(page, { settings: { distanceUnit: "mi" } });
  let body: Record<string, unknown> | undefined;
  await submitJson(page, "maintenance-rules", data => { body = data; return { ...RULE, ...data }; });
  await page.goto(`/fleet/maintenance-rules?culture=en-US&add=1&vehicleId=${VEHICLE.id}`);
  const dialog = page.getByRole("dialog");
  await dialog.locator("#fleet-name").fill("Mileage service");
  await dialog.getByRole("button", { name: "Save", exact: true }).click();
  await expect(dialog.getByRole("alert")).toContainText("at least one positive");
  expect(body).toBeUndefined();
  await dialog.locator("#fleet-intervalKm").fill("1000");
  await dialog.locator("summary").click();
  await dialog.locator("#fleet-nextDueOdometerKm").fill("7000");
  await dialog.getByRole("button", { name: "Save", exact: true }).click();
  await expect(dialog).toHaveCount(0);
  expect(body?.intervalKm).toBe(1609.344);
  expect(body?.nextDueOdometerKm).toBe(11265.408);
});

test("paused hour rule still requires an actual completion reading and Maintain-scoped lookup", async ({ page }) => {
  await setupFleet(page, { collections: { "work-orders": [ORDER], "maintenance-rules": [RULE] } });
  let query: URL | undefined, body: Record<string, unknown> | undefined;
  page.on("request", request => {
    const url = new URL(request.url());
    if (url.pathname.endsWith("/maintenance-rules")) query = url;
  });
  await submitJson(page, `work-orders/${ORDER.id}/complete`, data => { body = data; return { ...ORDER, ...data, status: "completed" }; });
  await page.goto("/fleet/work-orders?culture=en-US");
  await page.getByRole("button", { name: "Complete", exact: true }).click();
  const dialog = page.getByRole("dialog");
  await expect(dialog.getByText(/linked rule.*requires the actual engine-hours/)).toBeVisible();
  expect(query?.searchParams.get("activeWorkOrderId")).toBe(ORDER.id);
  expect(query?.searchParams.get("permission")).toBe("Permissions.Fleet.Maintain");
  expect(query?.searchParams.has("status")).toBe(false);
  await expect(dialog.locator("#fleet-engineHours")).toHaveValue("");
  await expect(dialog.locator("#fleet-engineHours")).toHaveAttribute("required", "");
  await dialog.locator("#fleet-actualCost").fill("5.250");
  await dialog.locator("#fleet-odometerKm").fill("10000");
  await dialog.getByRole("button", { name: "Confirm action" }).click();
  expect(body).toBeUndefined();
  await dialog.locator("#fleet-engineHours").fill("10.5");
  await dialog.getByRole("button", { name: "Confirm action" }).click();
  await expect(dialog).toHaveCount(0);
  expect(body).toMatchObject({ engineHours: 10.5, actualCost: 5.25, revision: 1 });
});

test("editing an interval preserves the explicit next threshold shown to the operator", async ({ page }) => {
  const rule = { ...RULE, intervalEngineHours: 10, nextDueEngineHours: 25 };
  await setupFleet(page, { collections: { "maintenance-rules": [rule] } });
  let body: Record<string, unknown> | undefined;
  await submitJson(page, `maintenance-rules/${rule.id}`, data => { body = data; return { ...rule, ...data }; });
  await page.goto("/fleet/maintenance-rules?culture=en-US");
  await page.getByRole("button", { name: "Edit", exact: true }).click();
  const dialog = page.getByRole("dialog");
  await dialog.locator("#fleet-intervalEngineHours").fill("20");
  await dialog.locator("summary").click();
  await expect(dialog.locator("#fleet-nextDueEngineHours")).toHaveValue("25");
  await dialog.getByRole("button", { name: "Save", exact: true }).click();
  await expect(dialog).toHaveCount(0);
  expect(body).toMatchObject({ intervalEngineHours: 20, nextDueEngineHours: 25, revision: 2 });
});

test("recurring run result uses server counts and pause preserves the active order", async ({ page }) => {
  const state = await setupFleet(page, { collections: { "maintenance-rules": [{ ...RULE, enabled: true }] } });
  await submitJson(page, "maintenance-rules/run-due", () => ({ evaluatedCount: 3, createdCount: 1, skippedActiveCount: 2, skippedRetiredCount: 0, workOrderIds: ["work-2"] }));
  let body: Record<string, unknown> | undefined;
  await submitJson(page, `maintenance-rules/${RULE.id}/pause`, data => {
    body = data; state.collections["maintenance-rules"] = [RULE]; return RULE;
  });
  await page.goto("/fleet/maintenance-rules?culture=en-US");
  await page.getByRole("button", { name: "Run due checks", exact: true }).click();
  await expect(page.getByRole("status").filter({ hasText: "Checked 3 rules" })).toContainText("Created 1 orders");
  await page.getByRole("button", { name: "Pause rule", exact: true }).click();
  await page.getByRole("button", { name: "Confirm action" }).click();
  await expect(page.getByRole("dialog")).toHaveCount(0);
  expect(body).toEqual({ revision: RULE.revision });
  await expect(page.getByRole("button", { name: "Resume rule", exact: true })).toBeVisible();
  await expect(page.getByText("WO-001", { exact: true })).toBeVisible();
});

test("expenses keep workspace currency and submit the final recorded amount", async ({ page }) => {
  await setupFleet(page);
  let body: Record<string, unknown> | undefined;
  await submitJson(page, "expenses", data => { body = data; return { id: "expense-1", ...data }; });
  await page.goto(`/fleet/expenses?culture=en-US&add=1&vehicleId=${VEHICLE.id}`);
  const dialog = page.getByRole("dialog");
  await expect(dialog.locator("#fleet-currency")).toHaveValue("OMR");
  await expect(dialog.locator("#fleet-currency")).toHaveAttribute("readonly", "");
  await dialog.locator("#fleet-category").selectOption("parking");
  await dialog.locator("#fleet-incurredOn").fill("2099-01-01");
  await dialog.locator("#fleet-amount").fill("3.250");
  await dialog.getByRole("button", { name: "Save", exact: true }).click();
  await expect(dialog.getByRole("alert")).toContainText("cannot be in the future");
  expect(body).toBeUndefined();
  await dialog.locator("#fleet-incurredOn").fill("2026-01-01");
  await dialog.getByRole("button", { name: "Save", exact: true }).click();
  await expect(dialog).toHaveCount(0);
  expect(body).toMatchObject({ category: "parking", currency: "OMR", amount: 3.25, vehicleId: VEHICLE.id });
});

test("part warranty validates bounds and uses the Maintain-scoped part lookup", async ({ page }) => {
  await setupFleet(page, { collections: { parts: [{ id: "part-1", sku: "FILTER-1", name: "Oil filter" }] } });
  let body: Record<string, unknown> | undefined, partsQuery: URL | undefined;
  page.on("request", request => { const url = new URL(request.url()); if (url.pathname.endsWith("/fleet/parts")) partsQuery = url; });
  await submitJson(page, "warranties", data => { body = data; return { id: "warranty-1", ...data }; });
  await page.goto("/fleet/warranties?culture=en-US&add=1");
  const dialog = page.getByRole("dialog");
  await dialog.locator("#fleet-scope").selectOption("part");
  await dialog.locator("#fleet-title").fill("Filter coverage");
  await dialog.locator("#fleet-provider").fill("Test provider");
  await dialog.locator("#fleet-partId").click();
  await dialog.getByRole("button", { name: "FILTER-1 · Oil filter", exact: true }).click();
  expect(partsQuery?.searchParams.get("permission")).toBe("Permissions.Fleet.Maintain");
  await dialog.getByRole("button", { name: "Save", exact: true }).click();
  await expect(dialog.getByRole("alert")).toContainText("Set an expiry date or odometer limit");
  expect(body).toBeUndefined();
  await dialog.locator("#fleet-startsOn").fill("2026-01-01");
  await dialog.locator("#fleet-expiresOn").fill("2027-01-01");
  await dialog.getByRole("button", { name: "Save", exact: true }).click();
  await expect(dialog).toHaveCount(0);
  expect(body).toMatchObject({ scope: "part", partId: "part-1", vehicleId: null, expiresOn: "2027-01-01" });
});

test("cost summary shows actual totals and an unavailable rate when no trip distance exists", async ({ page }) => {
  await setupFleet(page);
  const emptyReport = { ...EMPTY_COST_SUMMARY, fuelLitres: 0 };
  await page.route("**/api/v1/fleet/reports?*", route => route.fulfill({ json: emptyReport }));
  await page.route("**/api/v1/fleet/cost-summary?*", route => route.fulfill({ json: {
    ...EMPTY_COST_SUMMARY, maintenanceCost: 12.5, additionalExpenseCost: 3.25,
    totalCost: 15.75, costPerKm: null, categories: [{ category: "parking", amount: 3.25 }],
  } }));
  await page.goto("/fleet/reports?culture=en-US");
  await expect(page.getByRole("heading", { name: "Recorded operating costs", exact: true })).toBeVisible();
  await expect(page.getByText("OMR 15.750", { exact: true })).toBeVisible();
  await expect(page.getByText("No recorded distance", { exact: true })).toBeVisible();
  await expect(page.getByText(/inventory movements are not added again/)).toBeVisible();
});

test("view-only roles cannot enter competitive write forms or run automation", async ({ page }) => {
  await setupFleet(page, { grants: ["View"] });
  for (const [path, label] of [["maintenance-rules", "Add maintenance rule"], ["expenses", "Add expense"], ["warranties", "Add warranty"]]) {
    await page.goto(`/fleet/${path}?culture=en-US&add=1`);
    await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
    await expect(page.getByRole("button", { name: label, exact: true })).toHaveCount(0);
    await expect(page.getByRole("dialog")).toHaveCount(0);
    await expect(page.getByRole("button", { name: "Run due checks", exact: true })).toHaveCount(0);
  }
});

test("Arabic competitive routes fit a 360px viewport with localized headings", async ({ page }) => {
  await setupFleet(page, { locale: "ar-OM" });
  await page.setViewportSize({ width: 360, height: 800 });
  for (const [path, label] of [["maintenance-rules", "الصيانة الدورية"], ["expenses", "مصروفات المركبات"], ["warranties", "الضمانات"], ["setup", "تهيئة مساحة عملك"]]) {
    await page.goto(`/fleet/${path}?culture=ar-OM`);
    await expect(page.getByRole("heading", { name: label, exact: true }).first()).toBeVisible();
    await expect(page.locator("html")).toHaveAttribute("dir", "rtl");
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth + 1)).toBe(true);
  }
});
