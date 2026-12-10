import { expect, test, type BrowserContext } from "@playwright/test";
import { seedAuthedSession, TEST_USER, type SeededUser } from "../helpers/auth-seed";
import { installFleetMocks, VEHICLE } from "../helpers/fleet-mocks";
import { installShellMocks } from "../helpers/shell-mocks";

async function openVehicles(context: BrowserContext, who: SeededUser, locale: "en-US" | "ar-OM" = "en-US") {
  const page = await context.newPage();
  await seedAuthedSession(page, who);
  await installShellMocks(page);
  await installFleetMocks(page, { locale });
  await page.setViewportSize({ width: locale === "ar-OM" ? 390 : 1024, height: 820 });
  await page.goto(`/fleet/vehicles?culture=${locale}`, { waitUntil: "domcontentloaded" });
  return page;
}

test("vehicle views save, restore, and delete only inside the original tenant and user", async ({ context }) => {
  const name = "Workshop queue";
  const original = await openVehicles(context, TEST_USER);
  await original.getByPlaceholder("Search records…").fill("Fleet%20");
  await original.getByRole("combobox", { name: "Status", exact: true }).selectOption("maintenance");
  await original.getByText("Saved vehicle views", { exact: true }).click();
  await original.getByRole("textbox", { name: "View name" }).fill(name);
  await original.getByRole("button", { name: "Save current filters" }).click();
  await expect(original.getByRole("status").filter({ hasText: "View saved." })).toBeVisible();

  const differentUser = await openVehicles(context, { ...TEST_USER, sub: "ffa60e51-4c62-4856-b5ed-4d223bf3d40c" });
  await differentUser.getByText("Saved vehicle views", { exact: true }).click();
  await expect(differentUser.getByText("No saved views.", { exact: true })).toBeVisible();
  await expect(differentUser.getByPlaceholder("Search records…")).toHaveValue("");
  await expect(original.getByPlaceholder("Search records…")).toHaveValue("");
  await original.getByText("Saved vehicle views", { exact: true }).click();
  await expect(original.getByText("No saved views.", { exact: true })).toBeVisible();
  await original.close();
  await differentUser.close();

  const differentTenant = await openVehicles(context, { ...TEST_USER, tenant: "fleet-views-other" });
  await differentTenant.getByText("Saved vehicle views", { exact: true }).click();
  await expect(differentTenant.getByText("No saved views.", { exact: true })).toBeVisible();
  await expect(differentTenant.getByPlaceholder("Search records…")).toHaveValue("");
  await differentTenant.close();

  const restored = await openVehicles(context, TEST_USER, "ar-OM");
  await restored.route(url => url.pathname === "/api/v1/fleet/vehicles", route => {
    const query = new URL(route.request().url()).searchParams;
    const match = query.get("search") === "Fleet%20" && query.get("technicalStatus") === "maintenance";
    return route.fulfill({ json: { items: [{ ...VEHICLE, code: match ? "RESTORED-1" : "UNFILTERED-1" }],
      totalCount: 1, page: 1, pageSize: 20 } });
  });
  await expect(restored.getByPlaceholder("بحث في السجلات…")).toHaveValue("");
  await restored.getByText("عروض المركبات المحفوظة", { exact: true }).click();
  await restored.getByRole("combobox", { name: "العرض المحفوظ" }).selectOption({ label: name });
  await restored.getByRole("button", { name: "تطبيق العرض" }).click();
  await expect(restored.getByPlaceholder("بحث في السجلات…")).toHaveValue("Fleet%20");
  await expect(restored.getByRole("combobox", { name: "الحالة", exact: true })).toHaveValue("maintenance");
  await expect(restored.getByRole("button", { name: "RESTORED-1", exact: true })).toBeVisible();
  await restored.getByRole("button", { name: "حذف العرض" }).click();
  await expect(restored.getByText("لا توجد عروض محفوظة.", { exact: true })).toBeVisible();
  await expect(restored.getByPlaceholder("بحث في السجلات…")).toHaveValue("Fleet%20");
  await restored.reload({ waitUntil: "domcontentloaded" });
  await restored.getByText("عروض المركبات المحفوظة", { exact: true }).click();
  await expect(restored.getByText("لا توجد عروض محفوظة.", { exact: true })).toBeVisible();
});
