import { expect, test } from "@playwright/test";
import { setupFleet } from "../helpers/fleet-mocks";

const orderId = "88d9c013-2c49-4c80-9786-f3a15ccc8f23";
const lineId = "bb283041-c929-48b8-9b2d-9d5fa42937e8";
const partId = "5bce03c1-c211-4583-ab5a-ba6a4b574b48";
const unitId = "1533a769-cd43-487f-90fe-6b6a141ceedb";
const supplier = "Parts Supplier 5";
const order = { id: orderId, unitId, supplier, supplierReference: "PO-41", currency: "OMR", createdOnUtc: "2026-11-30T12:00:00Z" };
const part = { id: partId, unitId, sku: "PAD-20", name: "Brake pad", unit: "piece", quantity: 2, reorderPoint: 3, unitCost: 1, location: "A12", revision: 1 };
const pageOf = (items: unknown[]) => ({ items, totalCount: items.length, page: 1, pageSize: 20 });
const purchasePath = "/api/v1/fleet/purchase-orders";

test("Fleet purchaser approves explicitly and retries a partial receipt with the same request", async ({ page }) => {
  await setupFleet(page);
  let revision = 1;
  let status = "draft";
  let netReceivedQuantity = 0;
  const receiptRequests: unknown[] = [];
  const approvalRequests: { requestId: string; revision: number }[] = [];
  await page.route(url => url.pathname === purchasePath, route =>
    route.fulfill({ json: pageOf([{ ...order, status, revision }]) }));
  await page.route(url => url.pathname === `${purchasePath}/${orderId}`, route =>
    route.fulfill({ json: {
      order: { ...order, status, revision },
      lines: [{ id: lineId, partId, stockUnit: "piece", orderedQuantity: 0.3, netReceivedQuantity, unitPrice: 1 }],
    } }));
  await page.route(url => url.pathname === `${purchasePath}/${orderId}/approve`, async route => {
    approvalRequests.push(route.request().postDataJSON());
    status = "approved";
    revision = 2;
    await route.fulfill({ json: { orderId, orderRevision: revision, action: "approved" } });
  });
  await page.route(url => url.pathname === `${purchasePath}/${orderId}/receipts`, async route => {
    receiptRequests.push(route.request().postDataJSON());
    if (receiptRequests.length === 1) {
      netReceivedQuantity = 0.2;
      revision = 3;
      await route.fulfill({ status: 503, json: { status: 503 } });
      return;
    }
    if (receiptRequests.length === 3) {
      revision = 4;
      await route.fulfill({ status: 409, json: { status: 409 } });
      return;
    }
    await route.fulfill({ json: { orderId, orderRevision: revision, action: "received" } });
  });
  await page.goto("/fleet/parts?culture=en-US");
  await page.getByRole("button", { name: "Purchasing and stock" }).click();
  await page.getByRole("button", { name: supplier }).click();
  const details = page.getByRole("region", { name: supplier });
  await expect(details.getByText("Draft · Revision 1")).toBeVisible();
  await expect(details.getByRole("button", { name: "Record receipt" })).toHaveCount(0);
  await details.getByRole("button", { name: "Approve order" }).click();
  expect(approvalRequests).toHaveLength(0);
  await page.getByRole("dialog").getByRole("button", { name: "Confirm" }).click();
  await expect(details.getByText("Approved · Revision 2")).toBeVisible();
  expect(approvalRequests).toEqual([{ revision: 1, requestId: expect.any(String) }]);
  await details.getByRole("button", { name: "Record receipt" }).click();
  const dialog = page.getByRole("dialog");
  await dialog.getByRole("spinbutton", { name: "Quantity" }).fill("0.2");
  await dialog.getByRole("button", { name: "Confirm" }).click();
  await expect(dialog.getByRole("alert")).toContainText("may have recorded");
  await dialog.getByRole("button", { name: "Retry the same request" }).click();
  await expect(details.getByText("Approved · Revision 3")).toBeVisible();
  expect(receiptRequests).toEqual([
    { requestId: expect.any(String), revision: 2, lineId, quantity: 0.2 },
    receiptRequests[0],
  ]);
  await expect(details.getByText("0.2 piece")).toBeVisible();
  await expect(details.getByText("0.1 piece")).toBeVisible();

  await details.getByRole("button", { name: "Record receipt" }).click();
  await dialog.getByRole("spinbutton", { name: "Quantity" }).fill("0.1");
  await dialog.getByRole("button", { name: "Confirm" }).click();
  await expect(dialog.getByRole("button", { name: "Retry the same request" })).toHaveCount(0);
  await dialog.getByRole("button", { name: "Review latest order" }).click();
  await expect(details.getByText("Approved · Revision 4")).toBeVisible();
  expect(receiptRequests).toHaveLength(3);
  expect(receiptRequests[2]).toEqual({ requestId: expect.any(String), revision: 3, lineId, quantity: 0.1 });
});

test("Arabic read-only stock drilldown retains low-stock and owner-location filters", async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 820 });
  await setupFleet(page, { locale: "ar-OM", grants: ["View"], collections: {
    "purchase-orders": [{ ...order, status: "draft", revision: 1 }],
  } });
  await page.route(url => url.pathname === `${purchasePath}/${orderId}`, route =>
    route.fulfill({ json: { order: { ...order, status: "draft", revision: 1 }, lines: [] } }));
  await page.route(url => url.pathname === "/api/v1/fleet/stock-locations", route => {
    const query = new URL(route.request().url()).searchParams;
    const locations = query.get("lowStockOnly") === "true"
      ? [{ unitId, location: "A12", partCount: 4, lowStockPartCount: 1 }]
      : [];
    return route.fulfill({ json: pageOf(locations) });
  });
  await page.route(url => url.pathname === "/api/v1/fleet/stock-locations/parts", route => {
    const query = new URL(route.request().url()).searchParams;
    const matched = query.get("unitId") === unitId && query.get("location") === "A12" && query.get("lowStockOnly") === "true";
    return route.fulfill({ json: pageOf(matched ? [part] : []) });
  });
  await page.goto("/fleet/parts?culture=ar-OM");
  await page.getByRole("button", { name: "المشتريات والمخزون" }).click();
  const panel = page.getByRole("region", { name: "المشتريات والمخزون" });
  await panel.getByRole("button", { name: supplier }).click();
  await expect(panel.getByText("مسودة · المراجعة 1")).toBeVisible();
  await expect(panel.getByRole("button", { name: "أمر شراء جديد" })).toHaveCount(0);
  await expect(panel.getByRole("button", { name: "اعتماد أمر الشراء" })).toHaveCount(0);
  await panel.getByRole("button", { name: "مواقع المخزون" }).click();
  await panel.getByRole("checkbox", { name: "المخزون المنخفض فقط" }).check();
  await panel.getByRole("button", { name: "A12" }).click();
  await expect(panel.getByText("Brake pad · PAD-20")).toBeVisible();
});
