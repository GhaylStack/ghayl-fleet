import { expect, test } from "@playwright/test";
import { TEST_USER } from "../helpers/auth-seed";
import { setupFleet as setup, VEHICLE, TRIP } from "../helpers/fleet-mocks";
test("vehicle creation persists the reviewed fields through the authenticated tenant API", async ({
  page,
}) => {
  const state = await setup(page, { collections: { vehicles: [] } });
  let submitted: Record<string, unknown> | undefined;
  let headers: Record<string, string> = {};
  await page.route("**/api/v1/fleet/vehicles", async (route) => {
    if (route.request().method() !== "POST") {
      await route.fallback();
      return;
    }
    submitted = route.request().postDataJSON();
    headers = route.request().headers();
    state.collections.vehicles = [{ ...VEHICLE, ...submitted }];
    await route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify(state.collections.vehicles[0]),
    });
  });
  await page.goto("/fleet/vehicles?culture=en-US");
  await expect(
    page.getByRole("heading", { name: "Vehicles", exact: true }),
  ).toBeVisible();
  await page
    .getByRole("button", { name: "Add vehicle", exact: true })
    .first()
    .click();
  const dialog = page.getByRole("dialog");
  await dialog.getByLabel("Vehicle code").fill("NEW-22");
  await dialog.getByLabel("Registration / plate").fill("7421 B");
  await dialog
    .getByRole("textbox", { name: "Make required", exact: true })
    .fill("Nissan");
  await dialog
    .getByRole("textbox", { name: "Model required", exact: true })
    .fill("Patrol");
  await dialog.getByLabel("Model year").fill("2026");
  await dialog.getByRole("button", { name: "Save", exact: true }).click();
  await expect.poll(() => submitted?.code).toBe("NEW-22");
  expect(submitted).toMatchObject({
    make: "Nissan",
    model: "Patrol",
    year: 2026,
    odometerKm: 0,
    technicalStatus: "ready",
    seats: 5,
  });
  expect(submitted).not.toHaveProperty("tenantId");
  expect(headers.authorization).toMatch(/^Bearer /);
  expect(headers.tenant).toBe(TEST_USER.tenant);
  await expect(dialog).toHaveCount(0);
  await expect(page.getByRole("button", { name: "NEW-22" })).toBeVisible();
});
test("scheduling keeps the editor open after an actual availability conflict and sends the revision", async ({
  page,
}) => {
  await setup(page, { collections: { trips: [TRIP] } });
  let payload: Record<string, unknown> | undefined;
  await page.route(
    `**/api/v1/fleet/trips/${TRIP.id}/schedule`,
    async (route) => {
      payload = route.request().postDataJSON();
      await route.fulfill({
        status: 409,
        contentType: "application/problem+json",
        body: JSON.stringify({
          status: 409,
          title: "Vehicle is already booked",
        }),
      });
    },
  );
  await page.goto("/fleet/trips?culture=en-US");
  await page.getByRole("button", { name: "Schedule", exact: true }).click();
  const dialog = page.getByRole("dialog");
  await dialog
    .getByRole("button", { name: "Vehicle required", exact: true })
    .click();
  await dialog
    .getByRole("button", { name: "CAR-01 · 1234 AB · Toyota Corolla" })
    .click();
  await dialog.getByRole("button", { name: "Confirm action" }).click();
  await expect(dialog.getByRole("alert")).toContainText(
    "requested time is unavailable",
  );
  expect(payload).toMatchObject({
    vehicleId: VEHICLE.id,
    driverId: null,
    revision: 2,
  });
  await expect(dialog).toBeVisible();
  await expect(page.getByText("Scheduled", { exact: true })).toHaveCount(1); // filter option only; no optimistic status change
});
test("trip start and completion follow the server state and meter readings", async ({
  page,
}) => {
  const state = await setup(page, {
    collections: {
      trips: [{ ...TRIP, vehicleId: VEHICLE.id, status: "scheduled" }],
    },
  });
  const requests: Record<string, unknown>[] = [];
  await page.route(`**/api/v1/fleet/trips/${TRIP.id}/*`, async (route) => {
    const action = new URL(route.request().url()).pathname.split("/").at(-1);
    const body = route.request().postDataJSON();
    requests.push({ action, ...body });
    const next = {
      ...TRIP,
      vehicleId: VEHICLE.id,
      status: action === "start" ? "in-progress" : "completed",
      revision: action === "start" ? 3 : 4,
    };
    state.collections.trips = [next];
    await route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify(next),
    });
  });
  await page.goto("/fleet/trips?culture=en-US");
  await page.getByRole("button", { name: "Start", exact: true }).click();
  await page.getByRole("dialog").getByLabel("Odometer (km)").fill("10000");
  await page.getByRole("button", { name: "Confirm action" }).click();
  await expect(page.getByRole("dialog")).toHaveCount(0);
  await page.getByRole("button", { name: "Complete", exact: true }).click();
  await page.getByRole("dialog").getByLabel("Odometer (km)").fill("10120");
  await page.getByRole("button", { name: "Confirm action" }).click();
  await expect(page.getByRole("dialog")).toHaveCount(0);
  expect(requests).toEqual([
    { action: "start", odometerKm: 10000, revision: 2 },
    { action: "complete", odometerKm: 10120, notes: null, revision: 3 },
  ]);
  await expect(
    page.getByRole("button", { name: "Complete", exact: true }),
  ).toHaveCount(0);
});
test("a failed blocking inspection requires a work order and never preselects passing checks", async ({
  page,
}) => {
  await setup(page);
  let payload: Record<string, unknown> | undefined;
  await page.route("**/api/v1/fleet/inspections", async (route) => {
    payload = route.request().postDataJSON();
    await route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify({ id: "i1", ...payload, result: "fail" }),
    });
  });
  await page.goto(
    `/fleet/inspections?culture=en-US&add=1&vehicleId=${VEHICLE.id}`,
  );
  const dialog = page.getByRole("dialog");
  await dialog.getByLabel("Odometer (km)").fill("10000");
  const results = dialog.locator("select");
  await expect(results).toHaveCount(6);
  for (let i = 0; i < 6; i++) {
    await expect(results.nth(i)).toHaveValue("");
    await results.nth(i).selectOption(i === 1 ? "fail" : "pass");
  }
  await dialog
    .getByLabel("Finding or note 2")
    .fill("Brake pedal travel exceeds normal range");
  await dialog.getByLabel("Create a work order for failed checks").uncheck();
  await dialog.getByRole("button", { name: "Save", exact: true }).click();
  await expect(dialog.getByRole("alert")).toContainText(
    "must create a work order",
  );
  expect(payload).toBeUndefined();
  await dialog.getByLabel("Create a work order for failed checks").check();
  await dialog.getByRole("button", { name: "Save", exact: true }).click();
  await expect.poll(() => payload?.createWorkOrder).toBe(true);
  expect(payload?.blocksOperation).toBe(true);
  expect(payload?.items).toEqual(
    expect.arrayContaining([
      expect.objectContaining({ label: "Brakes", result: "fail" }),
    ]),
  );
});
test("fuel inputs convert miles and US gallons into canonical units and use the workspace time zone", async ({
  page,
}) => {
  await setup(page, { settings: { distanceUnit: "mi", volumeUnit: "gallon" } });
  let payload: Record<string, unknown> | undefined;
  await page.route("**/api/v1/fleet/fuel-entries", async (route) => {
    payload = route.request().postDataJSON();
    await route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify({ id: "f1", ...payload }),
    });
  });
  await page.goto(
    `/fleet/fuel-entries?culture=en-US&add=1&vehicleId=${VEHICLE.id}`,
  );
  const dialog = page.getByRole("dialog");
  await dialog.getByLabel("Odometer (mi)").fill("10000");
  await dialog.getByLabel("Fuel volume (US gal)").fill("10");
  await dialog
    .getByRole("spinbutton", { name: "Total cost required", exact: true })
    .fill("15");
  await dialog.getByLabel("Filled at").fill("2026-12-05T08:30");
  await expect(
    dialog.getByLabel("Energy type").locator('option[value="electric"]'),
  ).toHaveCount(0);
  await dialog.getByRole("button", { name: "Save", exact: true }).click();
  await expect.poll(() => payload?.litres).toBeCloseTo(37.854, 3);
  expect(payload?.odometerKm).toBeCloseTo(16093.44, 4);
  expect(payload?.filledOnUtc).toBe("2026-12-05T04:30:00.000Z");
});
test("CSV import validates before the explicit import and preserves quoted values", async ({
  page,
}) => {
  await setup(page);
  const calls: { validateOnly: boolean; vehicles: { make: string }[] }[] = [];
  await page.route("**/api/v1/fleet/vehicles/import", async (route) => {
    const body = route.request().postDataJSON();
    calls.push(body);
    await route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify({
        valid: true,
        imported: !body.validateOnly,
        count: 1,
        errors: [],
      }),
    });
  });
  await page.goto("/fleet/vehicles?culture=en-US");
  await page
    .getByRole("button", { name: "Import vehicles", exact: true })
    .click();
  await page.getByLabel("CSV file").setInputFiles({
    name: "fleet.csv",
    mimeType: "text/csv",
    buffer: Buffer.from(
      'code,registration,make,model,year\r\nNEW-01,XY-123,"Maker, Inc.",Model X,2026\r\n',
    ),
  });
  expect(calls).toHaveLength(0);
  await page.getByRole("button", { name: "Validate rows" }).click();
  await expect(
    page.getByRole("status").filter({ hasText: "rows passed validation" }),
  ).toBeVisible();
  expect(calls[0].validateOnly).toBe(true);
  expect(calls[0].vehicles[0].make).toBe("Maker, Inc.");
  await page.getByRole("button", { name: "Import 1 vehicles" }).click();
  await expect.poll(() => calls.length).toBe(2);
  expect(calls[1].validateOnly).toBe(false);
  await expect(page.getByRole("dialog")).toHaveCount(0);
});
test("view-only roles cannot open write flows, including a direct add URL", async ({
  page,
}) => {
  await setup(page, { grants: ["View"] });
  await page.goto("/fleet/vehicles?culture=en-US&add=1");
  await expect(
    page.getByRole("heading", { name: "Vehicles", exact: true }),
  ).toBeVisible();
  await expect(
    page.getByRole("button", { name: "Add vehicle", exact: true }),
  ).toHaveCount(0);
  await expect(
    page.getByRole("button", { name: "Edit", exact: true }),
  ).toHaveCount(0);
  await expect(page.getByRole("dialog")).toHaveCount(0);
});
test("workspace access is required before any fleet query is issued", async ({
  page,
}) => {
  await setup(page, { grants: [] });
  let calls = 0;
  page.on("request", (request) => {
    if (request.url().includes("/api/v1/fleet/")) calls++;
  });
  await page.goto("/fleet/vehicles?culture=en-US");
  await expect(
    page.getByRole("heading", { name: "Access is restricted" }),
  ).toBeVisible();
  expect(calls).toBe(0);
});
test("a new workspace shows actual empty state and an API error remains an error", async ({
  page,
}) => {
  await setup(page, { collections: { vehicles: [] } });
  await page.goto("/?culture=en-US");
  await expect(
    page.getByRole("heading", { name: "Start with your first vehicle" }),
  ).toBeVisible();
  await expect(
    page.getByText("Your first action will appear here."),
  ).toBeVisible();
  await page.route("**/api/v1/fleet/summary", (route) =>
    route.fulfill({
      status: 500,
      contentType: "application/problem+json",
      body: JSON.stringify({ status: 500 }),
    }),
  );
  await page.getByRole("button", { name: "Refresh", exact: true }).click();
  await expect(page.getByRole("alert")).toContainText(
    "could not load this view",
    { timeout: 20000 },
  );
  await expect(
    page.getByRole("heading", { name: "Start with your first vehicle" }),
  ).toHaveCount(0);
});
test("vehicle tabs filter on the server and QR opens the protected record URL", async ({
  page,
}) => {
  await setup(page);
  let requested = "";
  page.on("request", (request) => {
    if (request.url().includes("/fleet/work-orders?"))
      requested = request.url();
  });
  await page.goto(
    `/fleet/vehicles/${VEHICLE.id}?culture=en-US&tab=work-orders`,
  );
  await expect(
    page.getByRole("heading", { name: "Maintenance", exact: true }),
  ).toBeVisible();
  expect(new URL(requested).searchParams.get("vehicleId")).toBe(VEHICLE.id);
  await page.getByRole("link", { name: "Vehicle QR", exact: true }).click();
  await expect(
    page.getByRole("img", { name: "Vehicle QR", exact: true }),
  ).toHaveAttribute("src", /^data:image\/png;base64,/);
  await expect(
    page.getByText("Sign-in and workspace permissions are required.", {
      exact: false,
    }),
  ).toBeVisible();
});
test("Arabic mobile tables stay within the viewport and preserve RTL in dark mode", async ({
  page,
}) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await setup(page, { locale: "ar-OM" });
  await page.addInitScript(() => localStorage.setItem("GhaylFleet.theme", "dark"));
  await page.goto("/fleet/vehicles?culture=ar-OM");
  await expect(page.locator("html")).toHaveAttribute("dir", "rtl");
  await expect(page.locator("html")).toHaveClass(/dark/);
  await expect(
    page.getByRole("heading", { name: "المركبات", exact: true }),
  ).toBeVisible();
  await expect(page.getByRole("table")).toContainText("جاهزة");
  const overflow = await page.evaluate(
    () => document.documentElement.scrollWidth > window.innerWidth + 1,
  );
  expect(overflow).toBe(false);
  await expect(page.locator("body")).not.toContainText("vehicles.title");
  await expect(page.locator("body")).not.toContainText("field.technicalStatus");
});

for (const [locale, width, theme, add, upload, cancel] of [
  ["ar-OM", 320, "dark", "إضافة مركبة", "استيراد المركبات", "إلغاء السجل"],
  ["en-US", 360, "light", "Add vehicle", "Import vehicles", "Cancel record"],
] as const) {
  test(`mobile Fleet keyboard focus returns to the opener in ${locale} ${theme}`, async ({ page }) => {
    await page.setViewportSize({ width, height: 800 });
    await page.emulateMedia({ reducedMotion: "reduce" });
    await setup(page, { locale, collections: { trips: [TRIP] } });
    await page.addInitScript(value => localStorage.setItem("GhaylFleet.theme", value), theme);
    for (const [resource, name] of [["vehicles", add], ["trips", cancel]] as const) {
      await page.goto(`/fleet/${resource}?culture=${locale}`);
      const trigger = page.getByRole("button", { name, exact: true }).first();
      await trigger.focus();
      await expect(trigger).toBeFocused();
      await page.keyboard.press("Enter");
      const dialog = page.getByRole("dialog");
      await expect(dialog).toBeVisible();
      for (const key of ["Shift+Tab", "Tab", "Tab"]) {
        await page.keyboard.press(key);
        await expect(dialog.locator(":focus")).toHaveCount(1);
      }
      await page.keyboard.press("Escape");
      await expect(dialog).toBeHidden();
      await expect(trigger).toBeFocused();
      if (resource === "vehicles") {
        await expect(page.getByRole("button", { name: upload, exact: true })).toBeVisible();
      }
      expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1)).toBe(true);
    }
  });
}

test("scoped Fleet members select permitted units without Organizations.View", async ({
  page,
}) => {
  await setup(page, { grants: ["View", "Manage"], settings: { mode: "team" } });
  const unitId = "30000000-0000-0000-0000-000000000001";
  let lookupPermission = "";
  let organizationCalls = 0;
  let submitted: Record<string, unknown> | undefined;
  page.on("request", (request) => {
    if (request.url().includes("/api/v1/organizations/")) organizationCalls++;
  });
  await page.route("**/api/v1/fleet/units?**", (route) => {
    lookupPermission =
      new URL(route.request().url()).searchParams.get("permission") ?? "";
    return route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify([
        {
          id: unitId,
          name: "Northern operations",
          arabicName: "عمليات الشمال",
        },
      ]),
    });
  });
  await page.route(`**/api/v1/fleet/vehicles/${VEHICLE.id}`, (route) => {
    if (route.request().method() !== "PUT") return route.fallback();
    submitted = route.request().postDataJSON();
    return route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify({ ...VEHICLE, ...submitted, revision: 4 }),
    });
  });
  await page.goto("/fleet/vehicles?culture=en-US");
  await page.getByRole("button", { name: "Edit", exact: true }).click();
  const dialog = page.getByRole("dialog");
  await dialog.getByText("Optional", { exact: true }).click();
  await dialog
    .getByRole("button", { name: "Organizational unit", exact: true })
    .click();
  await dialog
    .getByRole("button", { name: "Northern operations", exact: true })
    .click();
  await dialog.getByRole("button", { name: "Save", exact: true }).click();
  await expect.poll(() => submitted?.unitId).toBe(unitId);
  expect(lookupPermission).toBe("Permissions.Fleet.Manage");
  expect(organizationCalls).toBe(0);
});
test("stock issues use a Maintain-scoped work order lookup and preserve the allocation", async ({
  page,
}) => {
  const part = {
    id: "part-1",
    sku: "FILTER-1",
    name: "Oil filter",
    unit: "piece",
    quantity: 20,
    reorderPoint: 5,
    unitCost: 3,
    location: "Shelf A",
    unitId: null,
    revision: 1,
  };
  const order = {
    id: "order-1",
    reference: "WO-001",
    vehicleId: VEHICLE.id,
    title: "Routine service",
    priority: "normal",
    status: "open",
    dueDate: null,
    blocksOperation: true,
    vendorName: null,
    estimatedCost: 20,
    actualCost: 0,
    notes: null,
    revision: 1,
    createdOnUtc: "2026-12-01T08:00:00Z",
    completedOnUtc: null,
  };
  await setup(page, {
    grants: ["View", "Maintain"],
    collections: { parts: [part], "work-orders": [order] },
  });
  let scopedQuery = "";
  let submitted: Record<string, unknown> | undefined;
  page.on("request", (request) => {
    if (request.url().includes("/fleet/work-orders?"))
      scopedQuery = request.url();
  });
  await page.route("**/api/v1/fleet/parts/part-1/movements", (route) => {
    submitted = route.request().postDataJSON();
    return route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify({ ...part, quantity: 18, revision: 2 }),
    });
  });
  await page.goto("/fleet/parts?culture=en-US");
  await page
    .getByRole("button", { name: "Stock movement", exact: true })
    .click();
  const dialog = page.getByRole("dialog");
  await dialog.getByLabel("Movement type").selectOption("issue");
  await dialog.getByLabel("Quantity").fill("2");
  await dialog.getByRole("button", { name: "Work order", exact: true }).click();
  await dialog
    .getByRole("button", { name: "WO-001 · Routine service", exact: true })
    .click();
  await dialog.getByLabel("Reason").fill("Scheduled filter replacement");
  await dialog.getByRole("button", { name: "Confirm action" }).click();
  await expect.poll(() => submitted?.workOrderId).toBe("order-1");
  expect(submitted).toMatchObject({ type: "issue", quantity: 2 });
  expect(new URL(scopedQuery).searchParams.get("permission")).toBe(
    "Permissions.Fleet.Maintain",
  );
  expect(new URL(scopedQuery).searchParams.get("status")).toBe("active");
});
test("server-side permission denial preserves unsaved edits", async ({
  page,
}) => {
  await setup(page);
  let attempts = 0;
  await page.route(`**/api/v1/fleet/vehicles/${VEHICLE.id}`, (route) => {
    if (route.request().method() !== "PUT") return route.fallback();
    attempts++;
    return route.fulfill({
      status: 403,
      contentType: "application/problem+json",
      body: JSON.stringify({ status: 403 }),
    });
  });
  await page.goto("/fleet/vehicles?culture=en-US");
  await page.getByRole("button", { name: "Edit", exact: true }).click();
  const dialog = page.getByRole("dialog");
  await dialog
    .getByRole("textbox", { name: "Make required", exact: true })
    .fill("Unsaved change");
  await dialog.getByRole("button", { name: "Save", exact: true }).click();
  await expect(dialog.getByRole("alert")).toContainText(
    "do not have permission",
  );
  await expect(
    dialog.getByRole("textbox", { name: "Make required", exact: true }),
  ).toHaveValue("Unsaved change");
  expect(attempts).toBe(1);
});
