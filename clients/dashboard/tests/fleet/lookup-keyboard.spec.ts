import { expect, test } from "@playwright/test";
import { setupFleet, VEHICLE } from "../helpers/fleet-mocks";

for (const configuration of [
  { locale: "ar-OM", dir: "rtl", theme: "dark", width: 320 },
  { locale: "en-US", dir: "ltr", theme: "light", width: 1440 },
] as const) {
  test(`Fleet lookup preserves keyboard focus and fits ${configuration.locale} at ${configuration.width}px`, async ({ page }) => {
    const longVehicle = { ...VEHICLE, registration: "SYNTHETIC-" + "A".repeat(80) };
    await setupFleet(page, { locale: configuration.locale, collections: { vehicles: [longVehicle] } });
    await page.addInitScript(theme => localStorage.setItem("GhaylFleet.theme", theme), configuration.theme);
    await page.setViewportSize({ width: configuration.width, height: 800 });
    await page.goto(`/fleet/warranties?culture=${configuration.locale}&add=1`);
    const dialog = page.getByRole("dialog");
    await expect(dialog).toBeVisible();
    await expect(page.locator("html")).toHaveAttribute("dir", configuration.dir);

    // In a part warranty the vehicle is optional, so the clear control exists
    // after a selection. Use the same real form in both languages.
    await dialog.locator("#fleet-scope").selectOption("part");
    const trigger = dialog.locator("#fleet-vehicleId");
    const options = dialog.locator("#fleet-vehicleId-options");
    await trigger.focus();
    await page.keyboard.press("Enter");
    await expect(trigger).toHaveAttribute("aria-expanded", "true");
    await expect(options.getByRole("textbox")).toBeFocused();
    const option = options.getByRole("button").filter({ hasText: longVehicle.registration });
    await expect(option).toBeVisible();
    await expect(option).toHaveAttribute("aria-pressed", "false");
    await page.keyboard.press("Tab");
    await expect(option).toBeFocused();
    await page.keyboard.press("Enter");
    await expect(options).toHaveCount(0);
    await expect(trigger).toBeFocused();
    await expect(trigger).toHaveAttribute("aria-expanded", "false");

    const row = trigger.locator("..");
    await expect(row.getByRole("button")).toHaveCount(2);
    expect(await row.evaluate(element => element.scrollWidth <= element.clientWidth + 1)).toBe(true);
    await page.keyboard.press("Tab");
    const clear = row.getByRole("button").last();
    await expect(clear).toBeFocused();
    await page.keyboard.press("Enter");
    await expect(row.getByRole("button")).toHaveCount(1);
    await expect(trigger).toBeFocused();
    await expect(dialog).toBeVisible();
    await expect(trigger).not.toContainText(longVehicle.registration);
  });
}
