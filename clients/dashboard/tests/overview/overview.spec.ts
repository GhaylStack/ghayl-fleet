import { expect, test } from "@playwright/test";
import { mockJsonResponse } from "../helpers/api-mocks";
import { installShellMocks, paged } from "../helpers/shell-mocks";
import { setupFleet, EMPTY_SUMMARY, SETTINGS } from "../helpers/fleet-mocks";
import { seedAuthedSession, TEST_USER } from "../helpers/auth-seed";

const INVOICE = {
  id: "inv-1",
  tenantId: "acme",
  invoiceNumber: "INV-2026-05",
  periodYear: 2026,
  periodMonth: 5,
  currency: "USD",
  subtotalAmount: 149,
  status: "Issued",
  createdAtUtc: "2026-05-01T00:00:00Z",
  issuedAtUtc: "2026-05-01T00:00:00Z",
  dueAtUtc: "2026-05-15T00:00:00Z",
  paidAtUtc: null,
  voidedAtUtc: null,
  notes: null,
  lineItems: [],
};

test.describe("Fleet overview (/)", () => {
  test.beforeEach(async ({ page }) => {
    await setupFleet(page);
  });
  test("renders the workspace header and operational counts returned by the API", async ({
    page,
  }) => {
    await mockJsonResponse(page, "**/api/v1/fleet/summary", {
      ...EMPTY_SUMMARY,
      totalVehicles: 12,
      availableVehicles: 8,
      activeTrips: 3,
      openWorkOrders: 2,
    });
    await page.goto("/");
    await expect(
      page.getByRole("heading", { name: "Your fleet, at a glance" }),
    ).toBeVisible();
    for (const title of [
      "All vehicles",
      "Available now",
      "Active trips",
      "Open work orders",
    ])
      await expect(page.getByText(title, { exact: true })).toBeVisible();
    await expect(
      page
        .getByRole("link")
        .filter({ has: page.getByText("All vehicles", { exact: true }) }),
    ).toContainText("12");
  });
  test("renders action center and recent activity with honest empty states", async ({
    page,
  }) => {
    await page.goto("/");
    await expect(
      page.getByRole("heading", { name: "Needs attention" }),
    ).toBeVisible();
    await expect(
      page.getByRole("heading", { name: "Recent activity" }),
    ).toBeVisible();
    await expect(
      page.getByText("Nothing needs your attention right now."),
    ).toBeVisible();
    await expect(
      page.getByText("Your first action will appear here."),
    ).toBeVisible();
  });
  test("without Fleet access no fleet or audit background calls are made", async ({
    page,
  }) => {
    await mockJsonResponse(page, "**/api/v1/identity/permissions", []);
    const calls: string[] = [];
    const errors: string[] = [];
    page.on("request", (request) => {
      if (/\/api\/v1\/(fleet|audits)/.test(new URL(request.url()).pathname))
        calls.push(request.url());
    });
    page.on("pageerror", (error) => errors.push(error.message));
    await page.goto("/");
    await expect(
      page.getByRole("heading", { name: "Access is restricted" }),
    ).toBeVisible();
    expect(calls).toEqual([]);
    expect(errors).toEqual([]);
  });
  test("Fleet activity comes from the scoped summary and links to the activity log", async ({
    page,
  }) => {
    await mockJsonResponse(page, "**/api/v1/fleet/summary", {
      ...EMPTY_SUMMARY,
      recentActivity: [
        {
          id: "activity-1",
          entityType: "trip",
          entityId: "trip-1",
          action: "started",
          summary: "TR-0042",
          createdOnUtc: "2026-12-05T08:00:00Z",
        },
      ],
    });
    await page.goto("/");
    const section = page.locator("section", {
      has: page.getByRole("heading", { name: "Recent activity" }),
    });
    await expect(section.getByText("TR-0042")).toBeVisible();
    await expect(section.getByText("Started", { exact: true })).toBeVisible();
    await expect(
      section.getByRole("link", { name: "Activity log" }),
    ).toHaveAttribute("href", "/fleet/activity");
  });
  test("quick-add actions remain inside their container at desktop widths", async ({
    page,
  }) => {
    for (const width of [1280, 2200]) {
      await page.setViewportSize({ width, height: 900 });
      await page.goto("/");
      const section = page.locator("section", {
        has: page.getByRole("heading", { name: "Quick add" }),
      });
      await expect(section.getByRole("link")).toHaveCount(6);
      await page.evaluate(() => document.fonts.ready);
      const overflow = await section
        .getByRole("link")
        .evaluateAll((links) =>
          links.some((link) => link.scrollWidth > link.clientWidth + 1),
        );
      expect(overflow, `quick add at ${width}px`).toBe(false);
    }
  });
  test("first-run view displays the configured workspace name, not the tenant identifier", async ({
    page,
  }) => {
    await mockJsonResponse(page, "**/api/v1/fleet/settings", {
      ...SETTINGS,
      workspaceName: "Acme Fleet",
    });
    await page.goto("/");
    await expect(page.getByText("Acme Fleet", { exact: true })).toBeVisible();
    await expect(
      page.getByRole("heading", { name: "Start with your first vehicle" }),
    ).toBeVisible();
  });
  test("the subscription grace banner remains visible above Fleet operations", async ({
    page,
  }) => {
    await mockJsonResponse(page, "**/api/v1/tenants/me/status**", {
      id: "acme",
      name: "Acme Corp",
      isActive: true,
      validUpto: new Date(Date.now() - 86400000).toISOString(),
      hasConnectionString: false,
      adminEmail: "admin@acme.com",
      issuer: null,
      plan: "Scale",
      expiryState: "InGrace",
      graceEndsUtc: new Date(Date.now() + 5 * 86400000).toISOString(),
    });
    await page.goto("/");
    await expect(
      page.getByRole("heading", { name: "Your fleet, at a glance" }),
    ).toBeVisible();
    await expect(page.getByText(/your subscription expired/i)).toBeVisible();
  });
  test("an expired subscription retains its persistent notice", async ({
    page,
  }) => {
    await mockJsonResponse(page, "**/api/v1/tenants/me/status**", {
      id: "acme",
      name: "Acme Corp",
      isActive: false,
      validUpto: new Date(Date.now() - 30 * 86400000).toISOString(),
      hasConnectionString: false,
      adminEmail: "admin@acme.com",
      issuer: null,
      plan: "Scale",
      expiryState: "Expired",
      graceEndsUtc: new Date(Date.now() - 16 * 86400000).toISOString(),
    });
    await page.goto("/");
    await expect(
      page.getByText(/your subscription has expired/i),
    ).toBeVisible();
    await expect(
      page.getByRole("button", { name: /dismiss subscription notice/i }),
    ).toHaveCount(0);
  });
});

test.describe("invoices (/invoices)", () => {
  test.beforeEach(async ({ page }) => {
    await seedAuthedSession(page, TEST_USER);
    await installShellMocks(page);
  });

  test("renders an invoice row from the API", async ({ page }) => {
    await mockJsonResponse(
      page,
      "**/api/v1/billing/invoices/me**",
      paged([INVOICE]),
    );
    await page.goto("/invoices");
    await expect(
      page.getByRole("heading", { name: /invoices/i }),
    ).toBeVisible();
    // Invoice number + status render in both a (hidden) mobile card and the
    // desktop table row; the desktop one is last in the DOM on a wide viewport.
    await expect(page.getByText("INV-2026-05").last()).toBeVisible();
    await expect(page.getByText("Issued").last()).toBeVisible();
  });

  test("shows the empty state when there are no invoices", async ({ page }) => {
    await mockJsonResponse(page, "**/api/v1/billing/invoices/me**", paged([]));
    await page.goto("/invoices");
    await expect(page.getByText(/no invoices yet/i)).toBeVisible();
  });

  test("filters by search term", async ({ page }) => {
    await mockJsonResponse(
      page,
      "**/api/v1/billing/invoices/me**",
      paged([INVOICE]),
    );
    await page.goto("/invoices");
    await expect(page.getByText("INV-2026-05").last()).toBeVisible();
    await page
      .getByPlaceholder(/search by invoice number/i)
      .fill("nomatch-xyz");
    await expect(page.getByText(/no invoices found/i)).toBeVisible();
  });

  test("paginates across pages using the PagedResult envelope", async ({
    page,
  }) => {
    const PAGE_1 = { ...INVOICE, id: "inv-1", invoiceNumber: "INV-2026-05" };
    const PAGE_2 = {
      ...INVOICE,
      id: "inv-2",
      invoiceNumber: "INV-2026-04",
      periodMonth: 4,
    };

    // Serve page 1 or page 2 based on the requested pageNumber so the next
    // control drives a real envelope transition. totalCount=2, totalPages=2.
    await page.route("**/api/v1/billing/invoices/me**", async (route) => {
      const url = new URL(route.request().url());
      const pageNumber = Number(url.searchParams.get("pageNumber") ?? "1");
      const item = pageNumber >= 2 ? PAGE_2 : PAGE_1;
      await route.fulfill({
        status: 200,
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(
          paged([item], {
            pageNumber,
            pageSize: 20,
            totalCount: 2,
            totalPages: 2,
          }),
        ),
      });
    });

    await page.goto("/invoices");
    // Header reflects the TRUE total, not the loaded page size.
    await expect(page.getByText(/showing 1 of 2 invoices/i)).toBeVisible();
    await expect(page.getByText("INV-2026-05").last()).toBeVisible();
    await expect(page.getByText("Page 1 of 2", { exact: true })).toBeVisible();

    await page.getByRole("button", { name: /next page/i }).click();

    await expect(page.getByText("INV-2026-04").last()).toBeVisible();
    await expect(page.getByText("Page 2 of 2", { exact: true })).toBeVisible();
  });
});
