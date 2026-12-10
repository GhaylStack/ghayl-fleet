import { expect, test } from "@playwright/test";
import { setupFleet } from "../helpers/fleet-mocks";

test("publishing a maintenance template version preserves the visible earlier definition", async ({ page }) => {
  await setupFleet(page);
  const templateId = "03454827-3ecb-4fd0-92cf-1c6b1b43ccbb";
  const route = "/api/v1/fleet/service-templates";
  const original = {
    templateId, version: 1, createdOnUtc: "2026-12-05T09:00:00Z",
    definition: {
      name: "Quarterly service", intervalDays: 90, intervalKm: null, intervalEngineHours: null,
      priority: "normal", blocksOperation: false,
    },
  };
  const versions = [original];
  const requests: unknown[] = [];
  await page.route(url => url.pathname === route, request =>
    request.fulfill({ json: {
      items: [{ id: templateId, unitId: null, revision: versions.length, currentVersion: versions[0] }],
      totalCount: 1, page: 1, pageSize: 20,
    } }));
  await page.route(url => url.pathname === `${route}/${templateId}/versions`, async request => {
    if (request.request().method() === "GET") {
      await request.fulfill({ json: { items: versions, totalCount: versions.length, page: 1, pageSize: 20 } });
      return;
    }
    const body = request.request().postDataJSON() as { revision: number; definition: typeof original.definition };
    requests.push(body);
    versions.unshift({ ...original, version: 2, definition: body.definition });
    await request.fulfill({
      json: { id: templateId, unitId: null, revision: 2, currentVersion: versions[0] },
    });
  });

  await page.goto("/fleet/maintenance-rules?culture=en-US");
  await page.getByRole("button", { name: "Service template library", exact: true }).click();
  await page.getByRole("button", { name: "Quarterly service", exact: true }).click();
  await expect(page.getByRole("option", { name: "Normal", exact: true })).toHaveCount(1);
  await page.getByLabel("Repeat every (days)", { exact: true }).fill("60");
  await page.getByRole("button", { name: "Publish new version", exact: true }).click();
  const history = page.getByRole("region", { name: "Version history" });
  await expect(history.getByText("Version 2", { exact: false })).toBeVisible();
  await expect(history.getByText("90", { exact: true })).toBeVisible();
  await expect(history.getByText("60", { exact: true })).toBeVisible();
  expect(requests).toEqual([{ revision: 1, definition: { ...original.definition, intervalDays: 60 } }]);
});
