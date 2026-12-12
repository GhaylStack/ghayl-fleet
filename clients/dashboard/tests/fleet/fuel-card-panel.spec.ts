import { expect, test } from "@playwright/test";
import { setupFleet } from "../helpers/fleet-mocks";

test("mapped preview is private, workspace-localized and removed when access is revoked", async ({ page }) => {
  await setupFleet(page, { locale: "en-US" });
  const requests: string[] = [];
  await page.route("**/api/v1/fleet/fuel-cards/**", route => {
    requests.push(new URL(route.request().url()).pathname);
    return route.fulfill({ status: 403, json: { detail: "synthetic-private-reason" } });
  });
  await page.goto("/fleet/fuel-entries?culture=en-US", { waitUntil: "domcontentloaded" });
  const button = page.getByRole("button", { name: "Reconcile fuel cards" });
  await expect(button).toBeVisible({ timeout: 30_000 });
  await button.click();
  const timestamp = "2026-01-01T20:30:00Z";
  const csv = ["provider,Reference,vehicleCode,occurredAt,amount,currency,litres,odometerKm",
    ["demo-private-vendor", "demo-private-reference", "CAR-01", timestamp, "3.125", "OMR", "12", "1010"].join(",")].join("\r\n");
  await page.locator('input[type="file"]').setInputFiles({ name: "synthetic.csv", mimeType: "text/csv", buffer: Buffer.from(csv) });
  await page.getByRole("combobox", { name: "Transaction reference" }).selectOption("Reference");
  await page.getByRole("button", { name: "Preview mapped rows" }).click();
  const preview = page.getByRole("list", { name: "Local preview" });
  await expect(preview.locator("time")).toHaveAttribute("datetime", new Date(timestamp).toISOString());
  await expect(preview).toContainText("Jan 2, 2026");
  await expect(preview).toContainText("Asia/Muscat");
  await expect(page.locator("body")).not.toContainText("demo-private");
  expect(requests).toEqual([]);
  await page.getByRole("button", { name: "Send for validation" }).click();
  await expect(page.getByText(/Access or records are unavailable/)).toBeVisible();
  await expect(page.locator("body")).not.toContainText("synthetic-private-reason");
  await expect(preview).toHaveCount(0);
  expect(requests).toEqual(["/api/v1/fleet/fuel-cards/validate"]);
});

test("Fleet.View alone does not expose reconciliation", async ({ page }) => {
  await setupFleet(page, { grants: ["View"] });
  await page.goto("/fleet/fuel-entries?culture=en-US", { waitUntil: "domcontentloaded" });
  await expect(page.locator(".fleet-workspace h1").first()).toBeVisible({ timeout: 30_000 });
  await expect(page.getByRole("button", { name: "Reconcile fuel cards" })).toHaveCount(0);
});
