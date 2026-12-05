import { expect, test } from "@playwright/test";
import { seedAuthedSession, TEST_USER } from "../helpers/auth-seed";
import { installAdminShellMocks, ADMIN_PERMS } from "../helpers/shell-mocks";

const cases = [
  {
    locale: "en-US", group: "Fleet", users: "Users", save: "Save permissions",
    labels: ["View fleet records", "Manage vehicles and people", "Dispatch trips and record fuel",
      "Manage maintenance and inventory", "Approve trips", "Configure workspace policies"],
  },
  {
    locale: "ar-OM", group: "المركبات والتشغيل", users: "المستخدمون", save: "حفظ الأذونات",
    labels: ["عرض سجلات المركبات والتشغيل", "إدارة المركبات والأفراد", "إسناد المهام وتسجيل الوقود",
      "إدارة الصيانة والمخزون", "اعتماد المهام", "إعدادات مساحة العمل"],
  },
] as const;

for (const scenario of cases) {
  test(`${scenario.locale}: Fleet grants have readable labels and save without organization escalation`, async ({ page }) => {
    await seedAuthedSession(page, { ...TEST_USER, permissions: [...ADMIN_PERMS] });
    await installAdminShellMocks(page);
    let grants = ["Permissions.Users.View"];
    let saved: string[] | undefined;
    await page.route("**/api/v1/identity/role-fleet/permissions", async route => {
      if (route.request().method() === "PUT") {
        const body = route.request().postDataJSON() as { roleId: string; permissions: string[] };
        expect(body.roleId).toBe("role-fleet");
        saved = [...body.permissions];
        grants = saved;
        await route.fulfill({ status: 204 });
        return;
      }
      await route.fulfill({ json: { id: "role-fleet", name: "Fleet operator", description: "Synthetic acceptance role", permissions: grants } });
    });
    await page.goto(`/roles/role-fleet?culture=${scenario.locale}`);
    const main = page.getByRole("main");
    await expect(page.locator("html")).toHaveAttribute("lang", scenario.locale);
    await expect(main.getByRole("heading", { name: scenario.group, exact: true })).toBeVisible();
    await expect(main.getByRole("heading", { name: scenario.users, exact: true })).toBeVisible();
    for (const label of scenario.labels) {
      await expect(main.getByText(label, { exact: true })).toBeVisible();
    }
    await main.getByText(scenario.labels[0], { exact: true }).click();
    await main.getByText(scenario.labels[2], { exact: true }).click();
    await main.getByRole("button", { name: scenario.save, exact: true }).click();
    await expect.poll(() => saved).toBeDefined();
    expect(saved?.sort()).toEqual(["Permissions.Fleet.Dispatch", "Permissions.Fleet.View", "Permissions.Users.View"]);
    expect(saved?.some(permission => permission.startsWith("Permissions.Organizations."))).toBe(false);
    expect(saved).not.toContain("Permissions.Fleet.Manage");
    expect(saved).not.toContain("Permissions.Fleet.Maintain");
    expect(saved).not.toContain("Permissions.Fleet.Approve");
    expect(saved).not.toContain("Permissions.Fleet.Settings");
  });
}
