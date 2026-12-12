import { expect, test, type Page } from "@playwright/test";
import { seedAuthedSession, TEST_USER } from "../helpers/auth-seed";
import { installShellMocks } from "../helpers/shell-mocks";

// Control the browser clock instead of racing a short warning window against
// page loading on a busy CI worker. These are test-only runtime settings; the
// production inactivity policy is unchanged.
const IDLE_MS = 60_000;
const WARNING_MS = 30_000;

test.beforeEach(async ({ page }) => {
  await page.clock.install();
  await page.route("**/config.json", (route) =>
    route.fulfill({
      status: 200,
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        apiBase: "",
        defaultTenant: "root",
        demoMode: false,
        inactivityIdleMs: IDLE_MS,
        inactivityWarningMs: WARNING_MS,
      }),
    }),
  );
  await seedAuthedSession(page, TEST_USER);
  // Defensive catch-all so a stray protected call can't 401→logout and race the
  // idle timer; the specific shell mocks register after this and win.
  await page.route("**/api/v1/**", (route) =>
    route.fulfill({
      status: 200,
      headers: { "Content-Type": "application/json" },
      body: "[]",
    }),
  );
  await installShellMocks(page);
});

async function openWarning(page: Page) {
  await page.goto("/settings/security");
  await expect(
    page.getByRole("button", { name: /change password/i }),
  ).toBeVisible();
  const lastActivity = await page.evaluate(() =>
    Number(localStorage.getItem("GhaylFleet.lastActivity")),
  );
  expect(lastActivity).toBeGreaterThan(0);
  await page.clock.pauseAt(lastActivity + IDLE_MS + 1_000);
  await expect(
    page.getByRole("dialog").getByText("Still there?"),
  ).toBeVisible();
}

test.describe("inactivity auto-logout", () => {
  test("shows the warning modal after the idle threshold", async ({ page }) => {
    await openWarning(page);
    await expect(page.getByRole("button", { name: "I'm here" })).toBeVisible();
  });

  test("'I'm here' dismisses the warning and keeps the session", async ({
    page,
  }) => {
    await openWarning(page);
    const stay = page.getByRole("button", { name: "I'm here" });
    await expect(stay).toBeVisible();

    await stay.click();

    await expect(page.getByText("Still there?")).toBeHidden();
    await expect(page).not.toHaveURL(/\/login$/);
  });

  test("signs out to /login with a notice when the countdown elapses", async ({
    page,
  }) => {
    await openWarning(page);
    await expect(page.getByRole("button", { name: "I'm here" })).toBeVisible();

    await page.clock.fastForward(WARNING_MS + 1_000);
    await expect(page).toHaveURL(/\/login$/);
    // Expiry has been observed; let the lazy login route finish its timers.
    await page.clock.resume();
    await expect(page.getByText(/signed out due to inactivity/i)).toBeVisible();
  });
});
