import { expect, test, type Page } from "@playwright/test";
import { setupFleet, VEHICLE } from "../helpers/fleet-mocks";

// Synthetic responses exercise the Dashboard contract only.
const id = "31000000-0000-0000-0000-000000000001",
  templateId = "32000000-0000-0000-0000-000000000001";
const rule = {
  id,
  vehicleId: VEHICLE.id,
  unitId: null,
  name: "Studio service",
  enabled: true,
  revision: 4,
  activeWorkOrderId: null,
  dueReasons: [],
};
const version = (n: number) => ({
  templateId,
  version: n,
  definition: {
    name: "Studio interval",
    intervalDays: null,
    intervalKm: 200,
    intervalEngineHours: null,
    priority: "high",
    blocksOperation: true,
  },
});
const source = { id: templateId, unitId: null, currentVersion: version(3) };
const path = "/api/v1/fleet/maintenance-rules/" + id;
const library = "/api/v1/fleet/service-templates";
const following = { mode: "follow", templateId, version: 2 };
async function open(
  page: Page,
  binding:
    typeof following | { mode: string; templateId: null; version: null } | null,
  options: {
    scoped?: boolean;
    ar?: boolean;
    view?: boolean;
    active?: boolean;
    conflict?: boolean;
  } = {},
) {
  const locale = options.ar ? "ar-OM" : "en-US";
  const current = {
    ...rule,
    unitId: options.scoped ? "workshop" : null,
    activeWorkOrderId: options.active ? "active" : null,
  };
  await setupFleet(page, {
    locale,
    grants: options.view ? ["View"] : ["View", "Maintain"],
    collections: { "maintenance-rules": [current] },
  });
  if (options.scoped)
    await page.route("**/api/v1/fleet/units?*", (route) =>
      route.fulfill({
        json: route.request().url().endsWith(".View")
          ? [{ id: "workshop", name: "Studio workshop", arabicName: null }]
          : [],
      }),
    );
  const writes: unknown[] = [];
  await page.route(
    (url) => url.pathname.startsWith(path) || url.pathname.startsWith(library),
    (route) => {
      const req = route.request(),
        key = new URL(req.url()).pathname;
      if (req.method() !== "GET") {
        writes.push([req.method(), key, req.postDataJSON()]);
        return options.conflict
          ? route.fulfill({
              status: 409,
              json: { detail: "private server detail" },
            })
          : route.fulfill({ json: { ...current, revision: 5 } });
      }
      if (key === path) return route.fulfill({ json: current });
      if (key === path + "/template")
        return route.fulfill({
          contentType: "application/json",
          body: JSON.stringify(binding),
        });
      if (key === library + "/" + templateId)
        return route.fulfill({ json: source });
      if (key.endsWith("/versions/2"))
        return route.fulfill({ json: version(2) });
      const items =
        key === library
          ? [
              source,
              {
                ...source,
                id: "unrelated",
                unitId: "outside",
                currentVersion: {
                  ...version(2),
                  templateId: "unrelated",
                  definition: { ...version(2).definition, name: "Other owner" },
                },
              },
            ]
          : [version(3), version(2)];
      return route.fulfill({
        json: { items, page: 1, pageSize: 20, totalCount: items.length },
      });
    },
  );
  await page.goto("/fleet/maintenance-rules?culture=" + locale);
  await page.getByText(rule.name, { exact: true }).first().click();
  await page
    .getByRole("button", {
      name: options.ar ? "مراجعة قالب الصيانة" : "Review service template",
    })
    .click();
  const panel = page.getByRole("region", {
    name: options.ar
      ? "قالب الصيانة لهذه القاعدة"
      : "Service template for this rule",
  });
  return { panel, writes };
}
for (const mode of ["copy", "follow"])
  test(
    "explicit " + mode + " uses the chosen version and threshold",
    async ({ page }) => {
      const { panel, writes } = await open(page, null);
      await panel.getByLabel("Template source").selectOption(templateId);
      await expect(panel).not.toContainText("Other owner");
      await panel
        .getByRole("combobox", { name: "Published version", exact: true })
        .selectOption("2");
      await panel.getByLabel("How to apply").selectOption(mode);
      const submit = panel.getByRole("button", { name: "Apply this version" });
      await expect(submit).toBeDisabled();
      await panel.getByRole("checkbox").check();
      await panel.getByLabel("Next odometer (km)").fill("240.5");
      await expect(submit).toBeDisabled();
      expect(writes).toEqual([]);
      await panel.getByRole("checkbox").check();
      await submit.click();
      await expect(panel).toHaveCount(0);
      expect(writes).toEqual([
        [
          "POST",
          path + "/template/apply",
          {
            revision: 4,
            selection: { templateId, version: 2, mode },
            schedule: {
              nextDueDate: null,
              nextDueOdometerKm: 240.5,
              nextDueEngineHours: null,
            },
          },
        ],
      ]);
    },
  );
test("advance pins both revisions and a conflict requires reopening", async ({
  page,
}) => {
  const { panel, writes } = await open(page, following, { conflict: true });
  const choice = panel.getByRole("combobox", {
    name: "Published version",
    exact: true,
  });
  await choice.selectOption("3");
  await expect(choice.locator('option[value="2"]')).toHaveCount(0);
  await panel.getByRole("checkbox").first().check();
  await panel.getByRole("button", { name: "Advance to this version" }).click();
  await expect(panel.getByRole("alert")).toContainText("Reopen");
  await expect(panel).not.toContainText("private server detail");
  expect(writes).toEqual([
    [
      "POST",
      path + "/template/advance",
      {
        revision: 4,
        templateId,
        expectedTemplateVersion: 2,
        version: 3,
        schedule: {
          nextDueDate: null,
          nextDueOdometerKm: null,
          nextDueEngineHours: null,
        },
      },
    ],
  ]);
});
test("redacted source and open work order permit only owner-authorized detach", async ({
  page,
}) => {
  const { panel, writes } = await open(
    page,
    { mode: "follow", templateId: null, version: null },
    { active: true },
  );
  await expect(panel).toContainText("Source details are unavailable");
  await expect(panel.getByRole("combobox")).toHaveCount(0);
  await panel.getByRole("checkbox").check();
  await panel
    .getByRole("button", { name: "Detach and keep current values" })
    .click();
  await expect(panel).toHaveCount(0);
  expect(writes).toEqual([
    ["POST", path + "/template/detach", { revision: 4 }],
  ]);
});
test("narrow Arabic viewer can inspect the binding without write controls", async ({
  page,
}) => {
  await page.setViewportSize({ width: 360, height: 760 });
  const { panel, writes } = await open(page, following, {
    view: true,
    ar: true,
  });
  await expect(panel).toContainText("للقراءة فقط");
  await expect(panel).toContainText("Studio interval");
  await expect(panel.getByRole("button")).toHaveCount(0);
  expect(
    await panel.evaluate(
      (el) =>
        el.scrollWidth <= el.clientWidth &&
        getComputedStyle(el).direction === "rtl",
    ),
  ).toBe(true);
  expect(writes).toEqual([]);
});

test("workspace Maintain without the owner's Maintain scope remains read only", async ({
  page,
}) => {
  const { panel, writes } = await open(page, following, { scoped: true });
  await expect(panel).toContainText("Studio workshop");
  await expect(panel).toContainText("Studio interval");
  await expect(panel).toContainText("Read only");
  await expect(panel.getByRole("button")).toHaveCount(0);
  expect(writes).toEqual([]);
});
