#!/usr/bin/env node
/**
 * Real installed-system acceptance. Requires fresh, already-running API, Admin
 * and Dashboard services and `npm ci` in clients/dashboard. Install the matching
 * Playwright Chromium with `npx playwright install --with-deps chromium` there.
 *
 * Required: FLEET_ACCEPTANCE_ROOT_PASSWORD_FILE (preferred), or SEED_ADMIN_PASSWORD.
 * Optional: FLEET_ACCEPTANCE_API_URL / _ADMIN_URL / _DASHBOARD_URL,
 * _TENANT (default installed-ui), _OUTPUT_DIR, _BROWSER_EXECUTABLE,
 * _BROWSER_ARGS_JSON, _DEPLOYMENT_LABEL. Non-loopback URLs require
 * FLEET_ACCEPTANCE_DISPOSABLE=1 as an explicit disposable-environment marker.
 *
 * Every business mutation and both authentications use the real user interface.
 * No response interception, JWT injection, direct API seeding, or demo data.
 * Run only against a disposable acceptance installation: records remain there.
 */
import assert from 'node:assert/strict';
import { randomBytes } from 'node:crypto';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const require = createRequire(join(root, 'clients/dashboard/package.json'));
const { chromium, expect } = require('@playwright/test');
const env = process.env;
const url = (value, fallback) => {
  const parsed = new URL(value || fallback);
  assert(['http:', 'https:'].includes(parsed.protocol), 'Acceptance URL must use HTTP(S)');
  assert(!parsed.username && !parsed.password && !parsed.search && !parsed.hash,
    'Acceptance URLs must not contain credentials, query strings or fragments');
  assert(['localhost', '127.0.0.1', '[::1]'].includes(parsed.hostname) || env.FLEET_ACCEPTANCE_DISPOSABLE === '1',
    'Non-loopback acceptance URLs require FLEET_ACCEPTANCE_DISPOSABLE=1');
  return parsed.href.replace(/\/$/, '');
};
const api = url(env.FLEET_ACCEPTANCE_API_URL, 'http://localhost:8080');
const admin = url(env.FLEET_ACCEPTANCE_ADMIN_URL, 'http://localhost:8081');
const dashboard = url(env.FLEET_ACCEPTANCE_DASHBOARD_URL, 'http://localhost:8082');
const apiOrigin = new URL(api).origin;
const out = resolve(env.FLEET_ACCEPTANCE_OUTPUT_DIR || join(root, '.artifacts/installed-browser'));
mkdirSync(out, { recursive: true });
const tenant = env.FLEET_ACCEPTANCE_TENANT || 'installed-ui';
assert(/^[a-z0-9][a-z0-9-]{2,63}$/.test(tenant), 'Acceptance tenant must be a valid, fresh identifier');
const tenantName = tenant === 'installed-ui' ? 'Installed UI acceptance' : `Installed UI acceptance (${tenant})`;
const tenantEmail = 'browser-admin@example.test';
const viewerEmail = 'browser-viewer@example.test';
const password = () => randomBytes(24).toString('base64url') + 'aA1!';
const tenantPassword = password(), viewerPassword = password();
let rootPassword;
const secrets = [tenantPassword, viewerPassword];
const checks = [], calls = [], writes = [], browserErrors = [], screenshots = [];
const allowedErrors = new Set();
const provisionStates = new Map();
const requestTimes = [];
let browser, activePage, stage = 'configuration', passed = false, failure;
const startedAtUtc = new Date().toISOString();
const recordIds = {};
const redact = value => {
  let text = String(value);
  for (const secret of secrets) if (secret) text = text.split(secret).join('[REDACTED]');
  return text.replace(/Bearer\s+[^\s"']+/gi, 'Bearer [REDACTED]')
    .replace(/([?&](?:access_token|token|code)=)[^&\s"']+/gi, '$1[REDACTED]')
    .replace(/eyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+/g, '[REDACTED_JWT]');
};
const check = (condition, label) => {
  assert(condition, label);
  checks.push({ stage, label });
  console.log('PASS ' + label);
};
const pace = async () => {
  // Production limits are 200 requests/user/minute and 300 requests/IP/minute.
  // Reserve headroom for a full page bootstrap, invalidation refetches, polling,
  // and other installation services. Count requests when they start, including
  // hub/SSE requests, so a burst cannot hide behind pending responses.
  let reported = false;
  while (requestTimes.filter(time => Date.now() - time < 61_000).length >= 120) {
    if (!reported) console.log('PACING requests within the production rate budget');
    reported = true;
    await new Promise(resolve => setTimeout(resolve, 1000));
  }
};
const step = async label => {
  stage = label;
  console.log('STEP ' + label);
  await pace();
};
// Use this only for navigation without a response listener already registered.
// readRoute and the few navigation assertions pace before creating their listener.
const go = async (page, href) => { await pace(); await page.goto(href); };
const pathOf = value => new URL(value).pathname.replace(/\/$/, '');
const apiPath = value => '/api/v1/' + value.replace(/^\//, '').replace(/\/$/, '');
// Capture the response body as soon as Playwright observes the matching response.
// Waiting for the UI click/navigation to finish first can destroy Chromium's
// network resource before result() reads it (Network.getResponseBody error).
const responseFor = (page, method, path, predicate = () => true) => page.waitForResponse(response =>
  new URL(response.url()).origin === apiOrigin && pathOf(response.url()) === apiPath(path) &&
  response.request().method() === method && predicate(response), { timeout: 45_000 })
  .then(async response => {
    // Consume the matched response immediately; if a navigation invalidates its
    // Chromium resource, report a controlled failure at the assertion site.
    // In particular, never leave a rejecting body-read promise unobserved.
    try { return { response, text: await response.text(), bodyError: null }; }
    catch (error) { return { response, text: null, bodyError: error?.message || String(error) }; }
  });
const allowError = (surface, method, path, status) =>
  allowedErrors.add([surface, method, apiPath(path), status].join('|'));
async function result(pending, label, expected = 200) {
  const { response, text, bodyError } = await pending;
  assert(!bodyError, `${label}: unable to read the matched API response body for ${response.request().method()} ${pathOf(response.url())}: ${bodyError}`);
  let data = null;
  if (text) {
    try { data = JSON.parse(text); } catch { data = text; }
  }
  if (data && typeof data === 'object') {
    secrets.push(data.accessToken, data.refreshToken);
  }
  const statuses = Array.isArray(expected) ? expected : [expected];
  assert(statuses.includes(response.status()), `${label}: HTTP ${response.status()}; ${redact(data?.detail || data?.title || '')}`);
  check(true, label);
  const request = response.request();
  if (request.method() !== 'GET') writes.push({
    surface: request.headers()['x-ghayl-app'] ?? null, method: request.method(),
    path: pathOf(response.url()), status: response.status(),
    id: typeof data === 'object' ? data?.id ?? data?.userId ?? null : null,
    revision: data?.revision ?? null,
  });
  return data;
}
function observe(page, surface) {
  page.setDefaultTimeout(25_000);
  page.on('pageerror', error => browserErrors.push({ surface, detail: redact(error.message) }));
  page.on('request', request => {
    if (new URL(request.url()).origin === apiOrigin) requestTimes.push(Date.now());
  });
  page.on('response', response => {
    const parsed = new URL(response.url());
    if (parsed.origin !== apiOrigin || !parsed.pathname.startsWith('/api/v1/')) return;
    const request = response.request(), headers = request.headers();
    calls.push({ surface, method: request.method(), path: pathOf(response.url()), status: response.status(),
      tenant: headers.tenant ?? null, app: headers['x-ghayl-app'] ?? null,
      authenticated: Boolean(headers.authorization?.startsWith('Bearer ')) });
    if (parsed.pathname.endsWith('/provisioning') && response.ok()) {
      response.json().then(data => provisionStates.set(parsed.pathname, data)).catch(() => {});
    }
  });
}
async function capture(page, name) {
  await page.evaluate(() => document.fonts.ready);
  // All password fields are masked even on failure. Never capture a revealed secret.
  const secretFields = page.locator('input[type="password"],input[autocomplete*="password"],input[id*="password" i],input[id*="pwd" i],input[name*="password" i]');
  await page.screenshot({ path: join(out, name + '.png'), fullPage: true, animations: 'disabled', mask: [secretFields] });
  screenshots.push(name + '.png');
}
const dateInput = date => date.toISOString().slice(0, 10);
const timeInput = date => {
  const parts = Object.fromEntries(new Intl.DateTimeFormat('en-CA', {
    timeZone: 'Asia/Muscat', year: 'numeric', month: '2-digit', day: '2-digit',
    hour: '2-digit', minute: '2-digit', hourCycle: 'h23',
  }).formatToParts(date).map(part => [part.type, part.value]));
  return `${parts.year}-${parts.month}-${parts.day}T${parts.hour}:${parts.minute}`;
};
const idOf = data => typeof data === 'string' ? data : data?.id;
const dlg = page => page.getByRole('dialog');
const fill = async (scope, values) => {
  for (const [key, value] of Object.entries(values)) await scope.locator('#fleet-' + key).fill(String(value));
};
async function lookup(page, field, option) {
  await pace();
  const dialog = dlg(page);
  await dialog.locator('#fleet-' + field).click();
  await dialog.locator('#fleet-' + field + '-options').getByRole('button', { name: option, exact: true }).click();
}
async function save(page, path, label, method = 'POST', expected = 200) {
  await pace();
  const pending = responseFor(page, method, path);
  await dlg(page).getByRole('button', { name: 'Save', exact: true }).click();
  const data = await result(pending, label, expected);
  await dlg(page).waitFor({ state: 'detached' });
  return data;
}
async function act(page, resource, record, action, label, button, configure) {
  await pace();
  const row = page.getByRole('row').filter({ hasText: record.reference || record.title || record.name || record.purpose });
  await row.getByRole('button', { name: button, exact: true }).click();
  if (configure) await configure(dlg(page));
  await pace();
  const pending = responseFor(page, 'POST', `fleet/${resource}/${record.id}/${action}`);
  await dlg(page).getByRole('button', { name: 'Confirm action', exact: true }).click();
  const data = await result(pending, label);
  await dlg(page).waitFor({ state: 'detached' });
  return data;
}
async function readRoute(page, route, path, label) {
  activePage = page;
  await pace();
  // An earlier mutation can invalidate React queries and start a GET on the
  // *old* document. That response can match our path just as navigation tears
  // down its network resource, even with immediate body capture. First finish
  // leaving the old document, then watch only requests from the fresh route.
  await page.goto('about:blank');
  const pending = responseFor(page, 'GET', path);
  await page.goto(dashboard + route);
  return result(pending, label);
}
async function login(page, base, selectedTenant, email, secret, label, expected = 200) {
  activePage = page;
  await go(page, base + '/login?culture=en-US');
  await page.getByRole('heading', { name: 'Welcome back', exact: true }).waitFor();
  await page.getByLabel('Tenant', { exact: true }).fill(selectedTenant);
  await page.getByLabel('Email', { exact: true }).fill(email);
  await page.getByLabel('Password', { exact: true }).fill(secret);
  await pace();
  const pending = responseFor(page, 'POST', 'identity/token/issue');
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  return result(pending, label, expected);
}

try {
  rootPassword = env.FLEET_ACCEPTANCE_ROOT_PASSWORD_FILE
    ? readFileSync(env.FLEET_ACCEPTANCE_ROOT_PASSWORD_FILE, 'utf8').trim()
    : env.SEED_ADMIN_PASSWORD;
  assert(rootPassword && rootPassword.length >= 8, 'Supply a generated root password using FLEET_ACCEPTANCE_ROOT_PASSWORD_FILE or SEED_ADMIN_PASSWORD');
  secrets.push(rootPassword);
  const launch = { headless: true, chromiumSandbox: !env.FLEET_ACCEPTANCE_BROWSER_EXECUTABLE };
  if (env.FLEET_ACCEPTANCE_BROWSER_EXECUTABLE) launch.executablePath = env.FLEET_ACCEPTANCE_BROWSER_EXECUTABLE;
  if (env.FLEET_ACCEPTANCE_BROWSER_ARGS_JSON) {
    launch.args = JSON.parse(env.FLEET_ACCEPTANCE_BROWSER_ARGS_JSON);
    assert(Array.isArray(launch.args) && launch.args.every(item => typeof item === 'string'), 'Browser args must be a JSON string array');
  }
  browser = await chromium.launch(launch);
  const adminContext = await browser.newContext({ viewport: { width: 1440, height: 1100 }, colorScheme: 'dark', timezoneId: 'UTC' });
  const adminPage = await adminContext.newPage();
  observe(adminPage, 'admin');
  const context = await browser.newContext({ viewport: { width: 1440, height: 1400 }, colorScheme: 'dark', timezoneId: 'UTC' });
  const page = await context.newPage();
  observe(page, 'dashboard');

  await step('Admin UI root sign-in and first tenant provisioning');
  await login(adminPage, admin, 'root', 'admin@root.com', rootPassword, 'Root administrator signs into the actual Admin UI');
  await adminPage.waitForURL(value => !value.pathname.startsWith('/login'));
  await go(adminPage, admin + '/tenants?culture=en-US');
  await adminPage.getByRole('button', { name: 'New tenant', exact: true }).click();
  await dlg(adminPage).locator('#ct-name').fill(tenantName);
  await dlg(adminPage).getByRole('button', { name: 'Edit', exact: true }).click();
  await dlg(adminPage).locator('#ct-id').fill(tenant);
  await dlg(adminPage).locator('#ct-adminEmail').fill(tenantEmail);
  await dlg(adminPage).locator('#ct-adminPassword').fill(tenantPassword);
  // The required issuer is initially hidden and derived asynchronously from
  // the identifier. Reveal it through the real UI and wait for the form state.
  // No injected state, validation bypass, or retries of a business mutation.
  const tenantDialog = dlg(adminPage);
  await tenantDialog.getByRole('button', { name: /advanced/i }).click();
  await expect(tenantDialog.locator('#ct-issuer')).toHaveValue(tenant);
  await expect(tenantDialog.locator('#ct-id')).toHaveValue(tenant);
  await expect(tenantDialog.locator('#ct-name')).toHaveValue(tenantName);
  await expect(tenantDialog.locator('#ct-adminEmail')).toHaveValue(tenantEmail);
  // Inspect only field IDs and validity flags; never log input values or secrets.
  const invalidFields = async () => tenantDialog.locator('form').evaluate(form =>
    Array.from(form.querySelectorAll('input, select, textarea'))
      .filter(field => !field.validity.valid || field.getAttribute('aria-invalid') === 'true')
      .map(field => ({ id: field.id, nativeInvalid: !field.validity.valid,
        ariaInvalid: field.getAttribute('aria-invalid') === 'true' })));
  const invalidBefore = await invalidFields();
  assert(invalidBefore.length === 0, 'Tenant form invalid before submit: ' + JSON.stringify(invalidBefore));
  await pace();
  const tenantCreated = responseFor(adminPage, 'POST', 'tenants');
  // Observe rejection even if the UI click fails before result() awaits it.
  void tenantCreated.catch(() => {});
  let createdTenant;
  try {
    await tenantDialog.getByRole('button', { name: 'Create tenant', exact: true }).click();
    createdTenant = await result(tenantCreated, 'Tenant and independent administrator requested through Admin UI', 201);
  } catch (error) {
    let invalidAfter = [];
    try {
      if (await tenantDialog.isVisible()) invalidAfter = await invalidFields();
    } catch { /* Preserve the original failure. */ }
    const tenantRequests = calls.filter(call => call.surface === 'admin' &&
      call.method === 'POST' && call.path === apiPath('tenants'));
    throw new Error('Tenant creation failed; invalid fields: ' + JSON.stringify(invalidAfter) +
      '; observed POST statuses: ' + JSON.stringify(tenantRequests.map(call => call.status)) +
      '; original error: ' + redact(error?.message || error));
  }
  check(createdTenant.id === tenant, 'Admin UI submits the requested operational tenant identifier');
  await adminPage.waitForURL(value => value.pathname === '/tenants/' + tenant);
  await expect.poll(() => {
    const state = provisionStates.get(apiPath(`tenants/${tenant}/provisioning`));
    if (state?.status === 'Failed') throw new Error('Tenant provisioning failed; inspect sanitized API logs');
    return state?.status;
  }, { timeout: 180_000, intervals: [500, 1000, 2000] }).toBe('Completed');
  check(true, 'Admin UI polling confirms tenant migrations and administrator provisioning completed');
  await capture(adminPage, 'admin-tenant-provisioned-en');

  await step('Dashboard tenant isolation and real authentication');
  allowError('dashboard', 'POST', 'identity/token/issue', 403);
  await login(page, dashboard, 'root', 'admin@root.com', rootPassword, 'Dashboard rejects platform SuperAdmin as designed', 403);
  await page.getByText(/SuperAdmin accounts must use the admin app/).waitFor();
  const auth = await login(page, dashboard, tenant, tenantEmail, tenantPassword, 'Tenant administrator signs into Dashboard through the real form');
  const claims = JSON.parse(Buffer.from(auth.accessToken.split('.')[1], 'base64url').toString('utf8'));
  check(claims.tenant === tenant, 'Issued Dashboard token belongs to the explicitly selected tenant');
  await page.getByRole('heading', { name: 'Your fleet, at a glance', exact: true }).waitFor();
  check(true, 'Actual server permissions open the operational Fleet overview');

  await step('Guided first workspace setup and persisted preferences');
  await page.getByRole('link', { name: 'Start guided setup', exact: true }).click();
  await fill(page, { workspaceName: 'Installed acceptance · synthetic data', currency: 'OMR', timeZone: 'Asia/Muscat' });
  await page.locator('input[name="fleet-setup-mode"][value="organization"]').check();
  await page.locator('#fleet-requireTripApproval').check();
  await page.locator('#fleet-requireDriverAssignment').check();
  await pace();
  const settingsSave = responseFor(page, 'PUT', 'fleet/settings');
  await page.getByRole('button', { name: 'Save and continue', exact: true }).click();
  await result(settingsSave, 'Guided setup persists workspace preferences through the actual settings API');
  await page.getByRole('heading', { name: 'Add the vehicles you manage', exact: true }).waitFor();
  await expect(page.getByRole('button', { name: 'Continue', exact: true })).toBeDisabled();
  check(true, 'First workspace setup requires an actual vehicle before the ready step');
  await page.getByRole('link', { name: 'Continue later', exact: true }).click();
  await go(page, dashboard + '/fleet/settings?culture=en-US');
  await pace();
  await page.reload();
  await expect(page.locator('#fleet-workspaceName')).toHaveValue('Installed acceptance · synthetic data');
  await expect(page.locator('input[name="fleet-mode"][value="organization"]')).toBeChecked();
  check(await page.evaluate(() => localStorage.getItem('GhaylFleet.dashboard.tenant')) === tenant,
    'Tenant choice and saved workspace preferences survive a full reload');

  await step('Organizational units through the actual Dashboard');
  await go(page, dashboard + '/organizations/types?culture=en-US');
  await page.getByRole('button', { name: 'Add unit type', exact: true }).click();
  await dlg(page).locator('#org-name').fill('Acceptance depot');
  await dlg(page).locator('#org-ar').fill('مستودع اختبار');
  const unitType = idOf(await save(page, 'organizations/types', 'Organizational unit type created through UI'));
  check(Boolean(unitType), 'Unit type has a persisted identifier');
  async function createUnit(name, code, arabicName) {
    await go(page, dashboard + '/organizations?culture=en-US');
    await page.getByRole('button', { name: 'Add unit', exact: true }).click();
    await dlg(page).locator('#org-name').fill(name);
    await dlg(page).locator('#org-ar').fill(arabicName);
    await dlg(page).locator('#org-code').fill(code);
    const id = idOf(await save(page, 'organizations/units', name + ' created through UI'));
    assert(id, 'New unit identifier');
    return id;
  }
  const unitA = await createUnit('Acceptance depot A', 'UI-A', 'مستودع الاختبار أ');
  const unitB = await createUnit('Acceptance depot B', 'UI-B', 'مستودع الاختبار ب');
  recordIds.unitA = unitA; recordIds.unitB = unitB;

  await step('Custom read-only role, registered member and Fleet scope grant');
  await go(page, dashboard + '/identity/roles?culture=en-US');
  await page.getByRole('button', { name: 'New role', exact: true }).click();
  await dlg(page).locator('#role-name').fill('Acceptance Fleet Viewer');
  await pace();
  const roleCreate = responseFor(page, 'POST', 'identity/roles');
  await dlg(page).getByRole('button', { name: 'Create role', exact: true }).click();
  const role = await result(roleCreate, 'Custom Fleet reader role created through UI');
  await page.waitForURL(value => value.pathname === '/identity/roles/' + role.id);
  await page.getByRole('searchbox', { name: 'Search permissions', exact: true }).fill('Permissions.Fleet.View');
  await expect(page.getByRole('checkbox')).toHaveCount(1);
  await page.locator('label').filter({ has: page.getByRole('checkbox') }).click();
  await expect(page.getByRole('checkbox')).toBeChecked();
  await pace();
  const roleRead = responseFor(page, 'GET', `identity/${role.id}/permissions`);
  const permissionSave = responseFor(page, 'PUT', `identity/${role.id}/permissions`);
  await page.getByRole('button', { name: 'Save changes', exact: true }).click();
  await result(permissionSave, 'Custom role saves only Fleet.View through the permission editor');
  const persistedRole = await result(roleRead, 'Custom role permissions read back from the server');
  check(persistedRole.permissions.length === 1 && persistedRole.permissions[0] === 'Permissions.Fleet.View', 'Read-only role has no Fleet mutation or global settings permission');
  await go(page, dashboard + '/identity/users?culture=en-US');
  await page.getByRole('button', { name: 'Register user', exact: true }).first().click();
  for (const [id, value] of Object.entries({ 'reg-first': 'Acceptance', 'reg-last': 'Viewer', 'reg-username': 'acceptance-viewer', 'reg-email': viewerEmail, 'reg-pwd': viewerPassword, 'reg-pwd2': viewerPassword }))
    await dlg(page).locator('#' + id).fill(value);
  await pace();
  const userCreate = responseFor(page, 'POST', 'identity/register');
  await dlg(page).getByRole('button', { name: 'Register user', exact: true }).click();
  const member = await result(userCreate, 'Read-only acceptance member registered through the actual UI', 201);
  assert(member.userId, 'Registered member identifier');
  recordIds.viewer = member.userId;
  await dlg(page).waitFor({ state: 'detached' });
  await go(page, dashboard + `/identity/users/${member.userId}?culture=en-US`);
  await pace();
  const confirmed = responseFor(page, 'POST', `identity/users/${member.userId}/confirm-email`);
  await page.getByRole('button', { name: 'Confirm email', exact: true }).click();
  await result(confirmed, 'Administrator confirms the test member email through UI', 204);
  await page.getByRole('switch', { name: 'Toggle Acceptance Fleet Viewer', exact: true }).check();
  await pace();
  const roleAssignment = responseFor(page, 'POST', `identity/users/${member.userId}/roles`);
  await page.getByRole('button', { name: 'Save changes', exact: true }).click();
  await result(roleAssignment, 'Custom read-only role assigned to the member through UI');
  await go(page, dashboard + `/organizations/units/${unitA}/grants?culture=en-US`);
  await page.getByRole('button', { name: 'Grant scope', exact: true }).click();
  await page.getByPlaceholder('Find an existing user', { exact: true }).fill(viewerEmail);
  await page.getByRole('option').filter({ hasText: viewerEmail }).click();
  await page.getByRole('button', { name: 'View units', exact: true }).click();
  await page.getByRole('menuitemradio', { name: 'View fleet records', exact: true }).click();
  // The organization form uses the browser timezone (UTC in this context),
  // unlike Fleet forms which explicitly display the configured workspace zone.
  await page.locator('#org-from').fill(new Date(Date.now() - 300000).toISOString().slice(0, 16));
  await pace();
  const granted = responseFor(page, 'POST', `organizations/units/${unitA}/grants`);
  await page.getByRole('button', { name: 'Save', exact: true }).click();
  await result(granted, 'Fleet.View scope granted for depot A using the real organization UI');
  await capture(page, 'dashboard-fleet-scope-grant-en');

  await step('Vehicle and driver registration');
  const futureDate = dateInput(new Date(Date.now() + 366 * 86400000));
  async function createVehicle(code, registration, unitName) {
    await go(page, dashboard + '/fleet/vehicles?culture=en-US');
    await page.getByRole('button', { name: 'Add vehicle', exact: true }).first().click();
    await fill(dlg(page), { code, registration, make: 'Test', model: 'Acceptance', year: new Date().getUTCFullYear(), odometerKm: 1000 });
    await dlg(page).locator('summary').click();
    await fill(dlg(page), { registrationExpiry: futureDate, insuranceExpiry: futureDate,
      notes: 'بيانات اختبار محفوظة فعليًا؛ ليست بيانات عميل.' });
    await lookup(page, 'unitId', unitName);
    return save(page, 'fleet/vehicles', code + ' persisted through the vehicle form');
  }
  let vehicle = await createVehicle('UI-001', 'TEST-UI-001', 'Acceptance depot A');
  const outsideVehicle = await createVehicle('UI-002', 'TEST-UI-002', 'Acceptance depot B');
  recordIds.vehicle = vehicle.id; recordIds.outsideVehicle = outsideVehicle.id;
  vehicle = await readRoute(page, `/fleet/vehicles/${vehicle.id}?culture=en-US`, `fleet/vehicles/${vehicle.id}`, 'Vehicle detail fetched after navigation');
  await pace();
  const vehicleReload = responseFor(page, 'GET', `fleet/vehicles/${vehicle.id}`);
  await page.reload();
  const persistedVehicle = await result(vehicleReload, 'Vehicle survives a full page reload');
  check(persistedVehicle.code === 'UI-001' && persistedVehicle.odometerKm === 1000 && persistedVehicle.unitId === unitA,
    'Persisted vehicle fields and owning unit match the submitted form');
  await go(page, dashboard + '/fleet/setup?culture=en-US');
  await page.getByRole('heading', { name: 'Add the vehicles you manage', exact: true }).waitFor();
  await page.getByRole('button', { name: 'Continue', exact: true }).click();
  await page.getByRole('heading', { name: 'Your workspace is ready to use', exact: true }).waitFor();
  await capture(page, 'dashboard-guided-setup-en');
  await page.getByRole('button', { name: 'Open Fleet overview', exact: true }).click();
  const setupPreference = await page.evaluate(() => Object.entries(localStorage)
    .filter(([key]) => key.startsWith('fleet.preference.v1:') && key.endsWith(':setup'))
    .map(([key, value]) => ({ key, progress: JSON.parse(value) })));
  check(setupPreference.length === 1 && setupPreference[0].key.startsWith(`fleet.preference.v1:${encodeURIComponent(tenant)}:`) &&
    setupPreference[0].progress.complete && setupPreference[0].progress.saved,
    'Guided setup resumes from browser-local account/workspace progress and completes using persisted vehicles');
  await go(page, dashboard + '/fleet/drivers?culture=en-US');
  await page.getByRole('button', { name: 'Add driver', exact: true }).first().click();
  await fill(dlg(page), { name: 'Acceptance Driver', licenseNumber: 'TEST-LIC-001', licenseCategories: 'B', licenseExpiry: futureDate });
  await dlg(page).locator('summary').click();
  await lookup(page, 'unitId', 'Acceptance depot A');
  const driver = await save(page, 'fleet/drivers', 'Driver and valid licence persisted through UI');
  recordIds.driver = driver.id;

  await step('Trip approval, schedule, start and completion');
  async function createTrip(title, start, end) {
    await go(page, dashboard + '/fleet/trips?culture=en-US');
    await page.getByRole('button', { name: 'Request a trip', exact: true }).first().click();
    await fill(dlg(page), { title, origin: 'Test depot A', destination: 'Test workshop', startUtc: timeInput(start), endUtc: timeInput(end) });
    await dlg(page).locator('summary').click();
    await lookup(page, 'unitId', 'Acceptance depot A');
    return save(page, 'fleet/trips', title + ' requested through UI');
  }
  async function selectResources() {
    await lookup(page, 'vehicleId', 'UI-001 · TEST-UI-001 · Test Acceptance');
    await lookup(page, 'driverId', 'Acceptance Driver · TEST-LIC-001');
  }
  let trip = await createTrip('Installed UI journey', new Date(Date.now() - 60000), new Date(Date.now() + 3600000));
  check(trip.status === 'pending-approval', 'Approval-required policy starts the trip pending approval');
  trip = await act(page, 'trips', trip, 'approve', 'Trip approved through UI', 'Approve');
  trip = await act(page, 'trips', trip, 'schedule', 'Trip scheduled through permission-scoped vehicle and driver lookups', 'Schedule', selectResources);
  check(trip.vehicleId === vehicle.id && trip.driverId === driver.id && trip.status === 'scheduled', 'Scheduled trip links the persisted vehicle and driver');
  trip = await act(page, 'trips', trip, 'start', 'Trip started through UI', 'Start', dialog => fill(dialog, { odometerKm: 1000 }));
  trip = await act(page, 'trips', trip, 'complete', 'Trip completed through UI', 'Complete', dialog => fill(dialog, { odometerKm: 1025, notes: 'Acceptance journey completed.' }));
  check(trip.status === 'completed' && trip.endOdometerKm === 1025, 'Trip completion preserves the final odometer');
  recordIds.trip = trip.id;

  await step('Fuel quick action and persisted history');
  await go(page, dashboard + `/fleet/vehicles/${vehicle.id}?culture=en-US`);
  await page.getByRole('button', { name: 'Log fuel', exact: true }).click();
  await fill(dlg(page), { odometerKm: 1025, litres: 10.5, totalCost: '2.100', station: 'Acceptance station' });
  const fuel = await save(page, 'fleet/fuel-entries', 'Vehicle quick action persists a liquid-fuel entry');
  const fuelHistory = await readRoute(page, `/fleet/vehicles/${vehicle.id}?tab=fuel-entries&culture=en-US`, 'fleet/fuel-entries', 'Fuel history read from persisted API data');
  check(fuelHistory.items.some(item => item.id === fuel.id && item.litres === 10.5 && item.totalCost === 2.1), 'Fuel history retains volume and OMR cost');
  await page.getByText('OMR 2.100', { exact: true }).waitFor();

  await step('Failed inspection and operational safety block');
  await go(page, dashboard + `/fleet/vehicles/${vehicle.id}?culture=en-US`);
  await page.getByRole('button', { name: 'Record inspection', exact: true }).click();
  await fill(dlg(page), { odometerKm: 1025 });
  const inspectionResults = dlg(page).locator('fieldset select');
  await expect(inspectionResults).toHaveCount(6);
  for (let index = 0; index < 6; index++) await inspectionResults.nth(index).selectOption(index === 1 ? 'fail' : 'pass');
  await dlg(page).getByLabel('Finding or note 2', { exact: true }).fill('Synthetic brake defect requiring workshop repair.');
  await dlg(page).locator('#fleet-blocksOperation').check();
  await dlg(page).locator('#fleet-createWorkOrder').check();
  const inspection = await save(page, 'fleet/inspections', 'Failed inspection creates a linked blocking work order');
  check(inspection.result === 'fail' && inspection.blocksOperation && Boolean(inspection.workOrderId), 'Failed inspection retains findings and a work-order link');
  const blockedVehicle = await readRoute(page, `/fleet/vehicles/${vehicle.id}?culture=en-US`, `fleet/vehicles/${vehicle.id}`, 'Vehicle safety state fetched after the failed inspection');
  check(blockedVehicle.technicalStatus === 'out-of-service', 'Blocking inspection marks the vehicle out of service');
  let blockedTrip = await createTrip('Safety-block acceptance', new Date(Date.now() + 7200000), new Date(Date.now() + 10800000));
  blockedTrip = await act(page, 'trips', blockedTrip, 'approve', 'Safety-check test trip approved', 'Approve');
  await page.getByRole('row').filter({ hasText: blockedTrip.reference }).getByRole('button', { name: 'Schedule', exact: true }).click();
  await selectResources();
  allowError('dashboard', 'POST', `fleet/trips/${blockedTrip.id}/schedule`, 409);
  await pace();
  const blockedSchedule = responseFor(page, 'POST', `fleet/trips/${blockedTrip.id}/schedule`);
  await dlg(page).getByRole('button', { name: 'Confirm action', exact: true }).click();
  await result(blockedSchedule, 'Real server rejects scheduling a vehicle with an unresolved safety defect', 409);
  await dlg(page).getByRole('alert').waitFor();
  await dlg(page).getByRole('button', { name: 'Cancel', exact: true }).click();
  blockedTrip = await act(page, 'trips', blockedTrip, 'cancel', 'Rejected safety-check request cancelled with an operational reason', 'Cancel record', dialog => fill(dialog, { reason: 'Acceptance verifies unsafe vehicles cannot be scheduled.' }));
  check(blockedTrip.status === 'cancelled', 'Cancelled request remains in the operational history');
  const workOrders = await readRoute(page, '/fleet/work-orders?culture=en-US', 'fleet/work-orders', 'Linked inspection work order loaded from the real collection');
  let order = workOrders.items.find(item => item.id === inspection.workOrderId);
  check(Boolean(order) && order.blocksOperation, 'Inspection work order is visible and blocks operation');
  order = await act(page, 'work-orders', order, 'start', 'Workshop repair started through UI', 'Start');
  recordIds.inspection = inspection.id; recordIds.workOrder = order.id;

  await step('Inventory receipt, work-order issue and return');
  await go(page, dashboard + '/fleet/parts?culture=en-US');
  await page.getByRole('button', { name: 'Add part', exact: true }).first().click();
  await fill(dlg(page), { sku: 'UI-BRAKE-001', name: 'Acceptance brake part', reorderPoint: 2, unitCost: 2, location: 'Test shelf A' });
  await dlg(page).locator('summary').click();
  await lookup(page, 'unitId', 'Acceptance depot A');
  let part = await save(page, 'fleet/parts', 'Inventory part created with zero opening stock');
  check(part.quantity === 0, 'Part creation does not fabricate opening stock');
  async function movement(type, quantity, expectedQuantity) {
    const updated = await act(page, 'parts', part, 'movements', `Stock ${type} persisted through UI`, 'Stock movement', async dialog => {
      await dialog.locator('#fleet-type').selectOption(type);
      await fill(dialog, { quantity, unitCost: 2, reason: 'Synthetic acceptance ' + type });
      if (['issue', 'return'].includes(type)) await lookup(page, 'workOrderId', order.reference + ' · ' + order.title);
    });
    check(updated.quantity === expectedQuantity, `Stock balance after ${type} is ${expectedQuantity}`);
    part = updated;
  }
  await movement('receipt', 5, 5);
  await movement('issue', 2, 3);
  await movement('return', 1, 4);
  recordIds.part = part.id;
  await pace();
  const movementRead = responseFor(page, 'GET', `fleet/parts/${part.id}/movements`);
  await page.getByRole('row').filter({ hasText: part.name }).getByRole('button', { name: 'Movement history', exact: true }).click();
  const movements = await result(movementRead, 'Persisted stock movement history is available from the part row');
  const movementItems = Array.isArray(movements) ? movements : movements.items;
  check(movementItems.length === 3 && movementItems.filter(item => item.workOrderId === order.id).length === 2,
    'Inventory audit trail contains receipt, linked issue and linked return');
  await page.keyboard.press('Escape');

  await step('Repair completion, safety clearance and reminder');
  await go(page, dashboard + '/fleet/work-orders?culture=en-US');
  order = await act(page, 'work-orders', order, 'complete', 'Work order completed with explicit safety verification and recorded total cost', 'Complete', async dialog => {
    await fill(dialog, { actualCost: '12.500', odometerKm: 1025, notes: 'Synthetic defect repaired; total includes issued parts.' });
    await dialog.locator('#fleet-safetyCheckPassed').check();
  });
  check(order.status === 'completed' && order.actualCost === 12.5, 'Completed repair preserves the operator-entered total cost');
  const repaired = await readRoute(page, `/fleet/vehicles/${vehicle.id}?culture=en-US`, `fleet/vehicles/${vehicle.id}`, 'Vehicle reloaded after maintenance completion');
  check(repaired.technicalStatus === 'ready', 'Completed linked repair clears the operational safety block');
  await go(page, dashboard + '/fleet/service-plans?culture=en-US');
  await page.getByRole('button', { name: 'Add reminder', exact: true }).first().click();
  await lookup(page, 'vehicleId', 'UI-001 · TEST-UI-001 · Test Acceptance');
  await fill(dlg(page), { name: 'Acceptance service due', dueOdometerKm: 1025 });
  let reminder = await save(page, 'fleet/service-plans', 'Preventive service reminder recorded at the reached meter');
  const dueSummary = await readRoute(page, '/?culture=en-US', 'fleet/summary', 'Overview reads the service-due aggregate');
  check(dueSummary.overdueServices === 1, 'Reached maintenance threshold appears as one service due');
  await go(page, dashboard + '/fleet/service-plans?culture=en-US');
  reminder = await act(page, 'service-plans', reminder, 'complete', 'Service reminder marked serviced through UI', 'Mark serviced');
  check(reminder.completed, 'Service completion persists');

  await step('Temporary vehicle assignment and recorded return');
  await go(page, dashboard + '/fleet/assignments?culture=en-US');
  await page.getByRole('button', { name: 'Assign vehicle', exact: true }).first().click();
  await lookup(page, 'vehicleId', 'UI-001 · TEST-UI-001 · Test Acceptance');
  await lookup(page, 'beneficiaryUnitId', 'Acceptance depot B');
  await fill(dlg(page), { startUtc: timeInput(new Date(Date.now() - 300000)), endUtc: timeInput(new Date(Date.now() + 3600000)), purpose: 'Acceptance unit-to-unit loan' });
  let assignment = await save(page, 'fleet/assignments', 'Vehicle assigned to a real receiving organizational unit');
  check(assignment.beneficiaryUnitId === unitB, 'Assignment points to the UI-created receiving unit');
  assignment = await act(page, 'assignments', assignment, 'return', 'Vehicle return recorded through UI', 'Record return');
  check(Boolean(assignment.returnedOnUtc), 'Vehicle return timestamp persists');

  await step('CSV validation, explicit import and invalid-batch atomicity');
  const year = new Date().getUTCFullYear();
  async function previewCsv(name, csv) {
    await page.getByRole('button', { name: 'Import vehicles', exact: true }).click();
    await dlg(page).locator('#fleet-import-file').setInputFiles({ name, mimeType: 'text/csv', buffer: Buffer.from(csv, 'utf8') });
    await pace();
    const pending = responseFor(page, 'POST', 'fleet/vehicles/import', response => JSON.parse(response.request().postData()).validateOnly === true);
    await dlg(page).getByRole('button', { name: 'Validate rows', exact: true }).click();
    return result(pending, name + ' validated by the real import endpoint');
  }
  await go(page, dashboard + '/fleet/vehicles?culture=en-US');
  const validPreview = await previewCsv('valid-vehicles.csv', `code,registration,make,model,year\nUI-IMPORT,TEST-IMPORT,Test,Imported,${year}\n`);
  check(validPreview.valid && !validPreview.imported && validPreview.count === 1, 'Valid CSV preview confirms no writes before explicit import');
  await pace();
  const importedResponse = responseFor(page, 'POST', 'fleet/vehicles/import', response => JSON.parse(response.request().postData()).validateOnly === false);
  await dlg(page).getByRole('button', { name: 'Import 1 vehicles', exact: true }).click();
  const imported = await result(importedResponse, 'Valid CSV imported only after explicit UI confirmation');
  check(imported.valid && imported.imported && imported.count === 1, 'Confirmed CSV import persists exactly one vehicle');
  await dlg(page).waitFor({ state: 'detached' });
  const invalidPreview = await previewCsv('invalid-vehicles.csv', `code,registration,make,model,year\nUI-REJECTED,TEST-REJECTED,Test,Rejected,${year}\nUI-001,TEST-DUPLICATE,Test,Duplicate,${year}\n`);
  check(!invalidPreview.valid && !invalidPreview.imported && invalidPreview.errors.length > 0, 'Invalid CSV preview identifies the duplicate and permits no import');
  await expect(dlg(page).getByRole('button', { name: /^Import \d+ vehicles$/ })).toHaveCount(0);
  await dlg(page).getByRole('button', { name: 'Cancel', exact: true }).click();
  const afterImport = await readRoute(page, '/fleet/vehicles?culture=en-US', 'fleet/vehicles', 'Vehicle list reloaded after both CSV previews');
  check(afterImport.totalCount === 3 && afterImport.items.some(item => item.code === 'UI-IMPORT') && !afterImport.items.some(item => item.code === 'UI-REJECTED'),
    'Invalid CSV preview writes no partial rows; only the explicitly confirmed vehicle exists');
  recordIds.importedVehicle = afterImport.items.find(item => item.code === 'UI-IMPORT').id;

  await step('Administrator report reconciliation');
  const report = await readRoute(page, '/fleet/reports?culture=en-US', 'fleet/reports', 'Administrator report loaded from the deployed API');
  check(report.vehicles.length === 3 && report.completedTrips === 1 && report.distanceKm === 25 && report.fuelLitres === 10.5 && report.fuelCost === 2.1 && report.maintenanceCost === 12.5,
    'Administrator report reconciles 25 km, 10.5 L, OMR 2.100 fuel and OMR 12.500 maintenance');
  await capture(page, 'dashboard-reports-en');

  await step('Scoped member sign-in, visibility boundary and scoped reports');
  const viewerContext = await browser.newContext({ viewport: { width: 1440, height: 1100 }, colorScheme: 'light', timezoneId: 'UTC' });
  const viewerPage = await viewerContext.newPage();
  observe(viewerPage, 'viewer');
  await login(viewerPage, dashboard, tenant, viewerEmail, viewerPassword, 'Scoped read-only member signs in with their own real credentials');
  await viewerPage.getByRole('heading', { name: 'Your fleet, at a glance', exact: true }).waitFor();
  const scopedVehicles = await readRoute(viewerPage, '/fleet/vehicles?culture=en-US', 'fleet/vehicles', 'Read-only member vehicle collection loaded through their actual session');
  check(scopedVehicles.totalCount === 2 && scopedVehicles.items.some(item => item.id === vehicle.id) &&
    scopedVehicles.items.some(item => item.id === recordIds.importedVehicle) && !scopedVehicles.items.some(item => item.id === outsideVehicle.id),
    'Scoped member sees depot A and workspace-shared records; depot B remains hidden');
  await expect(viewerPage.getByRole('button', { name: 'Add vehicle', exact: true })).toHaveCount(0);
  check(true, 'Read-only member is not offered vehicle creation');
  const scopedReport = await readRoute(viewerPage, '/fleet/reports?culture=en-US', 'fleet/reports', 'Scoped report loaded through the read-only member session');
  check(scopedReport.vehicles.length === 2 && scopedReport.vehicles.every(item => [vehicle.id, recordIds.importedVehicle].includes(item.vehicleId)) &&
    scopedReport.distanceKm === 25 && scopedReport.fuelCost === 2.1 && scopedReport.maintenanceCost === 12.5,
    'Scoped report includes the granted unit and workspace-shared records while excluding depot B');
  await capture(viewerPage, 'dashboard-scoped-report-en');
  allowError('viewer', 'GET', `fleet/vehicles/${outsideVehicle.id}`, 404);
  await pace();
  const forbiddenRead = responseFor(viewerPage, 'GET', `fleet/vehicles/${outsideVehicle.id}`);
  await viewerPage.goto(dashboard + `/fleet/vehicles/${outsideVehicle.id}?culture=en-US`);
  await result(forbiddenRead, 'Direct vehicle URL outside the granted unit is rejected by the real server', 404);
  await viewerPage.getByRole('alert').waitFor();
  check(!(await viewerPage.locator('body').innerText()).includes('TEST-UI-002'), 'Out-of-scope vehicle detail does not disclose its registration');
  await step('Custom CSV mapping, explicit import and reusable browser-local mapping');
  activePage = page;
  await go(page, dashboard + '/fleet/vehicles?culture=en-US');
  await page.getByRole('button', { name: 'Import vehicles', exact: true }).click();
  const customHeaders = 'Asset reference,Plate reference,Builder,Product line,Build year';
  await dlg(page).locator('#fleet-import-file').setInputFiles({ name: 'custom-columns.csv', mimeType: 'text/csv',
    buffer: Buffer.from(`${customHeaders}\nUI-MAPPED,TEST-MAPPED,Test,Mapped,${year}\n`, 'utf8') });
  for (const [field, index] of Object.entries({ code: 0, registration: 1, make: 2, model: 3, year: 4 }))
    await dlg(page).locator('#fleet-map-' + field).selectOption(String(index));
  await dlg(page).locator('#fleet-remember-mapping').check();
  await pace();
  const mappedPreviewResponse = responseFor(page, 'POST', 'fleet/vehicles/import', response => JSON.parse(response.request().postData()).validateOnly === true);
  await dlg(page).getByRole('button', { name: 'Validate rows', exact: true }).click();
  const mappedPreview = await result(mappedPreviewResponse, 'Custom column mapping validated through the real import API');
  check(mappedPreview.valid && !mappedPreview.imported, 'Mapped preview still requires an explicit import');
  await page.getByText('Column mapping saved in this browser.', { exact: true }).waitFor();
  const mappingPreference = await page.evaluate(() => Object.entries(localStorage)
    .filter(([key]) => key.startsWith('fleet.preference.v1:') && key.endsWith(':vehicle-import-columns'))
    .map(([key, value]) => ({ key, value })));
  check(mappingPreference.length === 1 && mappingPreference[0].key.startsWith(`fleet.preference.v1:${encodeURIComponent(tenant)}:`) &&
    mappingPreference[0].key.replace(/:vehicle-import-columns$/, '') === setupPreference[0].key.replace(/:setup$/, '') && !mappingPreference[0].value.includes('UI-MAPPED') &&
    !mappingPreference[0].value.includes('TEST-MAPPED'), 'Reusable mapping stores column names and indices without CSV row data');
  await pace();
  const mappedImportResponse = responseFor(page, 'POST', 'fleet/vehicles/import', response => JSON.parse(response.request().postData()).validateOnly === false);
  await dlg(page).getByRole('button', { name: 'Import 1 vehicles', exact: true }).click();
  const mappedImport = await result(mappedImportResponse, 'Custom mapped vehicle imported through explicit UI confirmation');
  check(mappedImport.imported && mappedImport.count === 1, 'Mapped import persists exactly one vehicle');
  await dlg(page).waitFor({ state: 'detached' });
  await page.getByRole('button', { name: 'Import vehicles', exact: true }).click();
  await dlg(page).locator('#fleet-import-file').setInputFiles({ name: 'reused-columns.csv', mimeType: 'text/csv',
    buffer: Buffer.from(`${customHeaders}\nUI-NOT-IMPORTED,TEST-NOT-IMPORTED,Test,PreviewOnly,${year}\n`, 'utf8') });
  await page.getByText('Your saved mapping was applied.', { exact: true }).waitFor();
  await expect(dlg(page).locator('#fleet-map-registration')).toHaveValue('1');
  check(true, 'A later file with the same columns reuses the account/workspace mapping');
  await dlg(page).getByRole('button', { name: 'Cancel', exact: true }).click();
  const mappedVehicles = await readRoute(page, '/fleet/vehicles?culture=en-US', 'fleet/vehicles', 'Mapped vehicle list reloaded from persistence');
  check(mappedVehicles.totalCount === 4 && mappedVehicles.items.some(item => item.code === 'UI-MAPPED') &&
    !mappedVehicles.items.some(item => item.code === 'UI-NOT-IMPORTED'), 'Reusing a saved mapping does not import unconfirmed rows');
  recordIds.mappedVehicle = mappedVehicles.items.find(item => item.code === 'UI-MAPPED').id;

  await step('Recurring maintenance creation, idempotent due checks and paused-rule completion');
  await go(page, dashboard + `/fleet/maintenance-rules?culture=en-US&add=1&vehicleId=${vehicle.id}`);
  await fill(dlg(page), { name: 'Acceptance recurring engine service', intervalEngineHours: 10 });
  await dlg(page).locator('summary').click();
  await fill(dlg(page), { nextDueEngineHours: 0 });
  let rule = await save(page, 'fleet/maintenance-rules', 'Recurring engine-hour rule persisted through UI');
  check(rule.enabled && rule.intervalEngineHours === 10 && rule.nextDueEngineHours === 0 && rule.dueReasons.includes('engine-hours'),
    'Recurring rule preserves the explicit first threshold and actual due reason');
  recordIds.maintenanceRule = rule.id;
  async function runDue(label) {
    await pace();
    const pending = responseFor(page, 'POST', 'fleet/maintenance-rules/run-due');
    await page.getByRole('button', { name: 'Run due checks', exact: true }).click();
    return result(pending, label);
  }
  await runDue('Operator runs due maintenance checks through UI');
  let rules = await readRoute(page, `/fleet/maintenance-rules?culture=en-US&vehicleId=${vehicle.id}`, 'fleet/maintenance-rules', 'Recurring rule reloaded after due evaluation');
  rule = rules.items.find(item => item.id === rule.id);
  check(Boolean(rule.activeWorkOrderId) && rule.generatedCount === 1, 'Due rule has exactly one persistent generated work order');
  const repeated = await runDue('Repeated due check completed through UI');
  check(repeated.createdCount === 0 && repeated.skippedActiveCount === 1, 'A repeated check does not duplicate an open maintenance order');
  rule = await act(page, 'maintenance-rules', rule, 'pause', 'Recurring rule paused through UI', 'Pause rule');
  check(!rule.enabled && Boolean(rule.activeWorkOrderId), 'Pause preserves the existing generated work order');
  const recurringOrders = await readRoute(page, `/fleet/work-orders?culture=en-US&vehicleId=${vehicle.id}`, 'fleet/work-orders', 'Generated maintenance order loaded through actual API');
  let recurringOrder = recurringOrders.items.find(item => item.id === rule.activeWorkOrderId);
  check(Boolean(recurringOrder), 'The generated work order is accessible in the vehicle maintenance history');
  await pace();
  const ruleLookup = responseFor(page, 'GET', 'fleet/maintenance-rules', response => {
    const query = new URL(response.url()).searchParams;
    return query.get('activeWorkOrderId') === recurringOrder.id && query.get('permission') === 'Permissions.Fleet.Maintain';
  });
  await page.getByRole('row').filter({ hasText: recurringOrder.reference }).getByRole('button', { name: 'Complete', exact: true }).click();
  const linkedRules = await result(ruleLookup, 'Work-order completion resolves its paused rule using the Maintain scope');
  check(linkedRules.items.length === 1 && !linkedRules.items[0].enabled, 'Paused linked rule remains visible to the completion workflow');
  await expect(dlg(page).locator('#fleet-engineHours')).toHaveValue('');
  await expect(dlg(page).locator('#fleet-engineHours')).toHaveAttribute('required', '');
  check(true, 'Actual engine-hours reading is required and is never inferred by the UI');
  await fill(dlg(page), { actualCost: '5.000', odometerKm: 1025, engineHours: 10, notes: 'Synthetic recurring service completed at the actual reading.' });
  await pace();
  const recurringCompleted = responseFor(page, 'POST', `fleet/work-orders/${recurringOrder.id}/complete`);
  await dlg(page).getByRole('button', { name: 'Confirm action', exact: true }).click();
  recurringOrder = await result(recurringCompleted, 'Recurring work order completed with explicit engine hours and cost');
  await dlg(page).waitFor({ state: 'detached' });
  check(recurringOrder.status === 'completed' && recurringOrder.actualCost === 5, 'Recurring completion persists its actual cost');
  rules = await readRoute(page, `/fleet/maintenance-rules?culture=en-US&vehicleId=${vehicle.id}`, 'fleet/maintenance-rules', 'Next maintenance threshold fetched after completion');
  rule = rules.items.find(item => item.id === rule.id);
  check(rule.nextDueEngineHours === 20 && rule.lastCompletedEngineHours === 10 && !rule.activeWorkOrderId && rule.dueReasons.length === 0,
    'Next service threshold advances from the actual completed reading');
  rule = await act(page, 'maintenance-rules', rule, 'resume', 'Recurring maintenance rule resumed through UI', 'Resume rule');
  check(rule.enabled, 'Resumed rule is enabled for the real recurring scheduler');
  await capture(page, 'dashboard-recurring-maintenance-en');

  await step('Vehicle expense and vehicle/part warranties');
  await go(page, dashboard + `/fleet/expenses?culture=en-US&add=1&vehicleId=${vehicle.id}`);
  await dlg(page).locator('#fleet-category').selectOption('parking');
  await fill(dlg(page), { incurredOn: timeInput(new Date()).slice(0, 10), amount: '3.250', vendor: 'Acceptance parking', reference: 'UI-EXPENSE-1' });
  await expect(dlg(page).locator('#fleet-currency')).toHaveValue('OMR');
  const expense = await save(page, 'fleet/expenses', 'Final actual vehicle expense persisted through UI');
  check(expense.amount === 3.25 && expense.category === 'parking' && expense.vehicleId === vehicle.id && expense.currency === 'OMR',
    'Expense retains the actual amount, category, vehicle and workspace currency');
  recordIds.expense = expense.id;
  await go(page, dashboard + `/fleet/warranties?culture=en-US&add=1&vehicleId=${vehicle.id}`);
  await fill(dlg(page), { title: 'Acceptance vehicle warranty', provider: 'Acceptance provider', startsOn: timeInput(new Date()).slice(0, 10),
    expiresOn: futureDate, odometerLimitKm: 1050 });
  await dlg(page).locator('summary').click();
  await fill(dlg(page), { warningKm: 100, policyReference: 'UI-WARRANTY-1' });
  const warranty = await save(page, 'fleet/warranties', 'Vehicle warranty persisted with date and odometer bounds');
  check(warranty.status === 'expiring' && warranty.remainingKm === 25 && warranty.warnings.includes('odometer-near-limit'),
    'Warranty proximity is calculated from the actual persisted vehicle odometer');
  recordIds.warranty = warranty.id;
  await page.getByRole('button', { name: 'Add warranty', exact: true }).first().click();
  await dlg(page).locator('#fleet-scope').selectOption('part');
  await lookup(page, 'partId', 'UI-BRAKE-001 · Acceptance brake part');
  await fill(dlg(page), { title: 'Acceptance part warranty', provider: 'Acceptance parts provider',
    startsOn: timeInput(new Date()).slice(0, 10), expiresOn: futureDate });
  const partWarranty = await save(page, 'fleet/warranties', 'Part warranty persisted through a Maintain-scoped inventory lookup');
  check(partWarranty.partId === part.id && partWarranty.partSku === 'UI-BRAKE-001' && partWarranty.partName === 'Acceptance brake part',
    'Part warranty returns readable part identity from the permission-checked server record');
  recordIds.partWarranty = partWarranty.id;
  await capture(page, 'dashboard-warranties-en');

  await step('Actual operating cost reconciliation and competitive feature scope');
  await pace();
  const costRead = responseFor(page, 'GET', 'fleet/cost-summary');
  await page.goto(dashboard + '/fleet/reports?culture=en-US');
  const costs = await result(costRead, 'Operating cost summary loaded from actual persisted expenses and work');
  check(costs.fuelCost === 2.1 && costs.maintenanceCost === 17.5 && costs.additionalExpenseCost === 3.25 &&
    costs.totalCost === 22.85 && costs.distanceKm === 25 && Math.abs(costs.costPerKm - 0.914) < 0.000001,
    'Operating costs reconcile OMR 2.100 fuel + 17.500 maintenance + 3.250 expense over 25 recorded km');
  check(costs.categories.some(item => item.category === 'parking' && item.amount === 3.25), 'Cost categories retain the actual parking expense');
  await expect(page.getByRole('heading', { name: 'Recorded operating costs', exact: true })).toBeVisible();
  await capture(page, 'dashboard-operating-costs-en');
  await pace();
  const scopedCostsRead = responseFor(viewerPage, 'GET', 'fleet/cost-summary');
  await viewerPage.goto(dashboard + '/fleet/reports?culture=en-US');
  const scopedCosts = await result(scopedCostsRead, 'New cost summary read through the real scoped member session');
  check(scopedCosts.vehicles.length === 3 && !scopedCosts.vehicles.some(item => item.vehicleId === outsideVehicle.id) &&
    scopedCosts.totalCost === 22.85 && scopedCosts.additionalExpenseCost === 3.25,
    'Cost summary includes authorized and workspace-shared records while excluding depot B');
  for (const [route, action] of [['maintenance-rules', 'Add maintenance rule'], ['expenses', 'Add expense'], ['warranties', 'Add warranty']]) {
    await readRoute(viewerPage, `/fleet/${route}?culture=en-US&add=1`, `fleet/${route}`, 'Scoped member reads ' + route + ' without write privileges');
    await expect(viewerPage.getByRole('button', { name: action, exact: true })).toHaveCount(0);
    await expect(dlg(viewerPage)).toHaveCount(0);
  }
  check(true, 'New recurring, expense and warranty pages respect the real member’s read-only role');
  await viewerContext.close();

  await step('Arabic, English, mobile layout and final real-data evidence');
  activePage = page;
  const finalSummary = await readRoute(page, '/?culture=en-US', 'fleet/summary', 'Final administrator overview reads persisted aggregates');
  check(finalSummary.totalVehicles === 4 && finalSummary.openWorkOrders === 0 && finalSummary.activeTrips === 0 && finalSummary.overdueServices === 0,
    'Completed operations leave no active trip, open repair or uncompleted service reminder');
  await page.getByRole('button', { name: /open profile menu/i }).click();
  await pace();
  const languageSave = responseFor(page, 'PUT', 'identity/profile');
  await page.getByRole('menuitem', { name: /العربية/ }).click();
  await result(languageSave, 'Arabic language preference saved through the real profile endpoint');
  await page.keyboard.press('Escape');
  await page.getByRole('heading', { name: 'أسطولك في لمحة', exact: true }).waitFor();
  check(await page.locator('html').getAttribute('dir') === 'rtl', 'Authenticated interface switches to Arabic RTL');
  await capture(page, 'dashboard-overview-ar-desktop');
  await go(page, dashboard + `/fleet/vehicles/${vehicle.id}`);
  await page.getByRole('heading', { name: 'UI-001 · TEST-UI-001', exact: true }).waitFor();
  await capture(page, 'dashboard-vehicle-ar-desktop');
  await page.setViewportSize({ width: 360, height: 800 });
  await page.emulateMedia({ colorScheme: 'light' });
  await go(page, dashboard + '/');
  await page.getByRole('heading', { name: 'أسطولك في لمحة', exact: true }).waitFor();
  check(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth + 1), 'Arabic phone overview has no horizontal overflow at 360 px');
  await capture(page, 'dashboard-overview-ar-mobile');
  await go(page, dashboard + `/fleet/vehicles/${vehicle.id}`);
  await page.getByRole('heading', { name: 'UI-001 · TEST-UI-001', exact: true }).waitFor();
  check(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth + 1), 'Arabic phone vehicle record has no horizontal overflow at 360 px');
  await capture(page, 'dashboard-vehicle-ar-mobile');
  for (const [route, heading, name] of [
    ['/fleet/maintenance-rules', 'الصيانة الدورية', 'dashboard-recurring-ar-mobile'],
    ['/fleet/warranties', 'الضمانات', 'dashboard-warranties-ar-mobile'],
    ['/fleet/expenses', 'مصروفات المركبات', 'dashboard-expenses-ar-mobile'],
  ]) {
    await go(page, dashboard + route);
    await page.getByRole('heading', { name: heading, exact: true }).first().waitFor();
    check(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth + 1), heading + ' fits the Arabic 360 px phone viewport');
    await capture(page, name);
  }
  await step('Installed responsive layouts and keyboard access');
  await page.emulateMedia({ colorScheme: 'light', reducedMotion: 'reduce' });
  for (const width of [320, 390, 768, 1440]) {
    await page.setViewportSize({ width, height: 900 });
    await go(page, dashboard + '/?culture=ar-OM');
    await expect(page.getByRole('heading', { name: 'أسطولك في لمحة', exact: true })).toBeVisible();
    const overviewFits = await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth + 1);
    check(overviewFits, 'Installed Arabic overview has no document overflow at ' + width + ' px');

    await go(page, dashboard + `/fleet/vehicles/${vehicle.id}?culture=en-US`);
    await expect(page.getByRole('heading', { name: 'UI-001 · TEST-UI-001', exact: true })).toBeVisible();
    const recordFits = await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth + 1);
    check(recordFits, 'Installed vehicle detail has no document overflow at ' + width + ' px');
  }
  await page.keyboard.press('Tab');
  const visibleKeyboardFocus = await page.evaluate(() => {
    const active = document.activeElement;
    if (!(active instanceof HTMLElement) || active === document.body || !active.matches(':focus-visible')) return false;
    const rectangle = active.getBoundingClientRect();
    return rectangle.width > 0 && rectangle.height > 0
      && rectangle.bottom > 0 && rectangle.right > 0
      && rectangle.top < innerHeight && rectangle.left < innerWidth;
  });
  check(visibleKeyboardFocus, 'A keyboard Tab reaches an on-screen focus target in the installed UI');

  const fleetCalls = calls.filter(call => call.path.startsWith('/api/v1/fleet/'));
  check(fleetCalls.length > 0 && fleetCalls.every(call => call.tenant === tenant && call.authenticated), 'Every observed Fleet request uses the selected tenant and real authenticated session');
  check(calls.some(call => call.surface === 'viewer' && call.path === '/api/v1/identity/permissions' && call.status === 200), 'Scoped member permissions are hydrated from the real server');
  const unexpectedErrors = calls.filter(call => call.status >= 400 && !allowedErrors.has([call.surface, call.method, call.path, call.status].join('|')));
  assert(unexpectedErrors.length === 0, 'Unexpected API errors: ' + JSON.stringify(unexpectedErrors));
  check(true, 'No unexpected API errors occurred during the installed UI workflow');
  check(browserErrors.length === 0, 'No uncaught JavaScript errors occurred during the installed UI workflow');
  passed = true;
} catch (error) {
  failure = { stage, type: error?.name || 'Error', detail: redact(error?.message || error) };
  console.error('FAIL ' + stage + ': ' + failure.detail);
  if (activePage && !activePage.isClosed()) {
    try { await capture(activePage, 'failure-masked'); } catch { /* Preserve the original failure. */ }
  }
} finally {
  if (browser) await browser.close();
  const evidence = {
    startedAtUtc, completedAtUtc: new Date().toISOString(), passed, failure,
    deployment: env.FLEET_ACCEPTANCE_DEPLOYMENT_LABEL || 'Already-running installation; runtime mode configured externally',
    surfaces: { api, admin, dashboard },
    browser: { source: env.FLEET_ACCEPTANCE_BROWSER_EXECUTABLE ? 'Explicit local executable override' : 'Matching installed Playwright Chromium',
      sandboxRequested: !env.FLEET_ACCEPTANCE_BROWSER_EXECUTABLE },
    scope: 'Actual Admin and Dashboard user interfaces with deployed API persistence; no intercepted responses, demo data, API seeding, injected JWT or authentication state.',
    data: 'Synthetic acceptance records created in the dedicated acceptance tenant and retained in the disposable installation.',
    onboarding: { loginDefaultTenant: 'root', operationalTenant: tenant,
      sequence: ['Root administrator signs into Admin', 'Admin UI creates tenant with an independent administrator account',
        'Admin UI waits for completed provisioning', 'Dashboard rejects platform SuperAdmin',
        'Dashboard signs in with the provisioned tenant identifier and tenant administrator account',
        'Selected tenant and saved workspace settings survive reload'] },
    checks, recordIds, apiCalls: calls, writes, screenshots, uncaughtBrowserErrors: browserErrors,
  };
  writeFileSync(join(out, 'evidence.json'), redact(JSON.stringify(evidence, null, 2)) + '\n', { mode: 0o600 });
  writeFileSync(join(out, 'README.md'), `# Installed browser acceptance\n\nResult: **${passed ? 'PASS' : 'FAIL'}**. ${checks.length} checks completed.\n\nThe screenshots show synthetic acceptance records created through the actual Admin and Dashboard interfaces and persisted by the deployed API. They are not customer records. No API responses were intercepted and no authentication state was injected. Password fields are masked.\n\nSee evidence.json for the exact steps, HTTP statuses, tenant scope, record identifiers and failure stage if any.\n`);
}
process.exitCode = passed ? 0 : 1;
