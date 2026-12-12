/**
 * Run only against a disposable local installation. Generates synthetic vehicle, fuel and decision records.
 * Set FLEET_TENANT, FLEET_USER, FLEET_PASSWORD or FLEET_PASSWORD_FILE for its non-root workspace administrator.
 * Optional FLEET_API_URL, FLEET_APP_URL, FLEET_ACCEPTANCE_BROWSER_EXECUTABLE, FLEET_FUEL_OUTPUT_DIR.
 * No source credentials, transaction references or HTTP bodies are written to the receipt.
 */
import { randomBytes } from "node:crypto";
import { createRequire } from "node:module";
import { readFileSync, mkdirSync, writeFileSync } from "node:fs";
import { resolve } from "node:path";

const require = createRequire(new URL("../clients/dashboard/package.json", import.meta.url));
const { chromium } = require("@playwright/test");
const env = process.env;
function local(url) {
  const u = new URL(url);
  if (!["localhost", "127.0.0.1", "[::1]"].includes(u.hostname) ||
      !["http:", "https:"].includes(u.protocol) || u.href !== u.origin + "/") throw Error("Require loopback origin");
  return u.origin;
}
const api = local(env.FLEET_API_URL || "http://localhost:8080");
const app = local(env.FLEET_APP_URL || "http://localhost:8082");
const tenant = env.FLEET_TENANT;
const email = env.FLEET_USER;
const secret = env.FLEET_PASSWORD_FILE ? readFileSync(env.FLEET_PASSWORD_FILE, "utf8").trim() : env.FLEET_PASSWORD;
const output = env.FLEET_FUEL_OUTPUT_DIR && resolve(env.FLEET_FUEL_OUTPUT_DIR);
if (!tenant || tenant.toLowerCase() === "root" || !email || !secret) throw Error("Disposable workspace credentials required");
if (output) mkdirSync(output, {recursive: true});
const checks = [];
let step = "launch";
let language = "en-US";
const record = label => checks.push(language + " " + label);
const ensure = (condition, label) => { if (!condition) { step = label; throw Error(); } };
const browser = await chromium.launch({ executablePath: env.FLEET_ACCEPTANCE_BROWSER_EXECUTABLE || undefined });
const result = { synthetic: true, installed: true, passed: false, checks };
try {
  for (language of ["en-US", "ar-OM"]) {
    const arabic = language === "ar-OM";
    const t = (en, ar) => arabic ? ar : en;
    const context = await browser.newContext({
      viewport: { width: arabic ? 390 : 1366, height: 940 }, colorScheme: arabic ? "dark" : "light",
    });
    const page = await context.newPage();
    page.setDefaultTimeout(30000);
    const button = name => page.getByRole("button", { name, exact: true });
    step = "login";
    await page.goto(app + "/login?culture=en-US");
    await page.getByLabel("Tenant", { exact: true }).fill(tenant);
    await page.getByLabel("Email", { exact: true }).fill(email);
    await page.getByLabel("Password", { exact: true }).fill(secret);
    const signIn = page.waitForResponse(r => r.url() === api + "/api/v1/identity/token/issue" && r.request().method() === "POST");
    await button("Sign in").click();
    const token = (await (await signIn).json()).accessToken;
    ensure(token, "missing token");
    await page.waitForURL(url => !url.pathname.startsWith("/login"));
    const code = "DEMO-" + randomBytes(4).toString("hex").toUpperCase();
    const reference = "REF-" + code;
    function privateResponse(data) {
      ensure(!JSON.stringify(data).includes(reference) && !JSON.stringify(data).includes("demo-private-vendor"), "unexpected identifiers");
    }
    async function call(path, data, expected = 200, anonymous = false) {
      const response = await context.request.fetch(api + "/api/v1/fleet/" + path, {
        method: data ? "POST" : "GET", maxRedirects: 0,
        headers: anonymous ? { tenant } : { tenant, Authorization: "Bearer " + token },
        data,
      });
      ensure(response.status() === expected, step + " HTTP " + response.status());
      if (path.startsWith("fuel-cards/")) {
        ensure(response.headers()["cache-control"]?.includes("no-store"), "cache headers");
        privateResponse(await response.text());
      }
      if (response.ok()) return response.json();
    }
    step = "scoped data creation";
    const now = new Date(Date.now() - 120000);
    const occurredAt = now.toISOString();
    const settings = await call("settings");
    const currency = settings.currency;
    const vehicle = await call("vehicles", { code, registration: code, make: "Demo", model: "Synthetic",
      year: now.getUTCFullYear(), odometerKm: 1000, fuelType: "petrol" });
    const vehicleId = vehicle.id;
    const fuel = await call("fuel-entries", { vehicleId, filledOnUtc: occurredAt, odometerKm: 1010,
      litres: 12, totalCost: 3.125, fuelType: "petrol" });
    const query = new URLSearchParams({
      from: new Date(+now - 86400000).toISOString().slice(0,10),
      to: new Date(+now + 86400000).toISOString().slice(0,10), vehicleId,
    });
    const costs = () => call("cost-summary?" + query);
    const baseline = await costs();
    ensure(baseline.totalCost === 3.125 && baseline.fuelCost === 3.125, "starting costs");
    record("seeded unique vehicle and fuel entry, verified cost");
    const pending = { vehicleId, limit: 20, after: null };
    step = "anonymous rejection";
    await call("fuel-cards/pending", pending, 401, true);
    step = "strict body rejection";
    await call("fuel-cards/pending", { ...pending, unrecognized: reference }, 400);
    record("no-store on anonymous and invalid requests, no sensitive payload reflection");
    const open = async () => {
      const profile = await context.request.get(api + "/api/v1/identity/profile", {
        headers: { tenant, Authorization: "Bearer " + token },
      });
      ensure(profile.ok(), "read locale");
      const saved = (await profile.json()).locale;
      await page.goto(app + "/fleet/fuel-entries?culture=" + (saved || language));
      if (saved && saved !== language) {
        step = "change saved locale";
        await page.getByRole("button", { name: /open profile menu|فتح قائمة الملف الشخصي/i }).click();
        const write = page.waitForResponse(r => r.request().method() === "PUT" && r.url().includes("/identity/profile"));
        await page.getByRole("menuitem", { name: arabic ? /العربية|Arabic/ : /English/ }).first().click();
        ensure((await write).ok(), "save locale");
      }
      await button(t("Reconcile fuel cards", "مطابقة بطاقات الوقود")).click();
    };
    const chooseVehicle = async () => {
      await page.locator("#fleet-vehicleId").click();
      const options = page.locator("#fleet-vehicleId-options");
      await options.locator("input").fill(code);
      await options.getByRole("button", { name: new RegExp(code) }).click();
    };
    async function submit(path, name) {
      step = "browser " + path;
      const pendingResponse = page.waitForResponse(r => r.url() === api + "/api/v1/fleet/fuel-cards/" + path &&
        r.request().method() === "POST");
      await button(name).click();
      const response = await pendingResponse;
      ensure(response.status() === 200, path + " HTTP " + response.status());
      ensure(response.headers()["cache-control"]?.includes("no-store"), "browser no-store");
      const data = await response.json();
      privateResponse(data);
      return { data, sent: response.request().postDataJSON() };
    }
    step = "custom mapping";
    await open();
    const csv = ["provider,Reference,vehicleCode,occurredAt,amount,currency,litres,odometerKm",
      ["demo-private-vendor", reference, code, occurredAt, "3.125", currency, "12", "1010"].join(",")].join("\r\n");
    await page.locator('input[type="file"]').setInputFiles({ name: "synthetic.csv", mimeType: "text/csv", buffer: Buffer.from(csv) });
    await page.getByRole("combobox", { name: t("Transaction reference", "مرجع المعاملة") }).selectOption("Reference");
    await button(t("Preview mapped rows", "معاينة الصفوف المرتبطة")).click();
    await page.getByRole("list", { name: t("Local preview", "المعاينة المحلية") }).waitFor();
    privateResponse(await page.locator("body").innerText());
    const validation = await submit("validate", t("Send for validation", "إرسال للتحقق"));
    ensure(validation.data.validated === 1 && (await call("fuel-cards/pending", pending)).items.length === 0,
      "preview cannot write");
    await page.getByRole("checkbox", { name: /I reviewed all rows|راجعت جميع الصفوف/ }).check();
    const imported = await submit("import", t("Import reviewed rows", "استيراد الصفوف المراجعة"));
    ensure(imported.data.imported === 1, "import count");
    step = "duplicate prevention";
    await call("fuel-cards/import", imported.sent, 409);
    record("CSV mapping, private preview, server validation without writes, explicit import, duplicate conflict");
    step = "scoped vehicle lookup";
    await chooseVehicle();
    const queue = await submit("pending", t("Load pending transactions", "عرض المعاملات المعلّقة"));
    ensure(queue.data.items.length === 1, "single imported transaction");
    const detail = await submit("review", t("Review row 1", "مراجعة الصف 1"));
    ensure(detail.data.candidateStatus === "single" && detail.data.candidates[0].fuelEntryId === fuel.id, "candidate identity");
    async function decide(label, sequence, state) {
      step = "decision " + sequence;
      await page.getByRole("radio", { name: label, exact: true }).check();
      await page.getByRole("checkbox", { name: /I confirm this recorded decision|أؤكد تسجيل هذا القرار/ }).check();
      const receipt = await submit("decisions", t("Record decision", "تسجيل القرار"));
      ensure(receipt.data.sequence === sequence && receipt.data.state === state, "decision state");
      const replay = await call("fuel-cards/decisions", receipt.sent);
      ensure(replay.id === receipt.data.id, "idempotent retry");
      await page.getByText(t("Decision recorded. Sequence ", "حُفظ القرار. رقم التسلسل ") + sequence, { exact: true }).waitFor();
      if (sequence < 5) await submit("review", t("Review this decision again", "مراجعة هذا القرار مجددًا"));
    }
    const match = t("Link the single verified entry", "ربط سجل الوقود الوحيد بعد التحقق");
    await decide(match, 1, "matched");
    await decide(t("Undo an incorrect link", "إلغاء ربط خاطئ"), 2, "unmatched");
    await decide(t("Reject as unrelated", "رفض لعدم الصلة"), 3, "rejected");
    await decide(t("Reopen a rejected transaction", "إعادة فتح معاملة مرفوضة"), 4, "unmatched");
    await decide(match, 5, "matched");
    record("match, unmatch, reject, reopen and rematch with idempotent retries");
    step = "reload and history";
    await open();
    await chooseVehicle();
    const reviewed = await submit("reviewed", t("Revisit reviewed transactions", "عرض المعاملات التي سبق مراجعتها"));
    ensure(reviewed.data.items.length === 1 && reviewed.data.items[0].sequence === 5, "reloaded decisions");
    await submit("review", t("Review row 1", "مراجعة الصف 1"));
    await submit("history", t("Decision history", "سجل القرارات"));
    step = "history rendering";
    const list = page.getByRole("list", { name: t("Decision history", "سجل القرارات") });
    await list.waitFor();
    ensure(await list.getByRole("listitem").count() === 5, "all decisions visible");
    privateResponse(await page.locator("body").innerText());
    ensure(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1), "viewport layout");
    if (output) await list.locator("xpath=../..").screenshot({ path: resolve(output, "fuel-" + language + ".png") });
    record("decision history persists across reload and fits the viewport");
    const final = await costs();
    ensure(final.totalCost === baseline.totalCost && final.fuelCost === baseline.fuelCost, "no new costs");
    record("unchanged total and fuel cost");
    await context.close();
  }
  result.passed = true;
} catch (error) {
  result.failedStep = language + " " + step;
  result.errorType = error.name;
  process.exitCode = 1;
} finally {
  await browser.close();
  const receipt = JSON.stringify(result, null, 2);
  if (output) writeFileSync(resolve(output, "fuel.json"), receipt + "\n");
  console.log(receipt);
}
