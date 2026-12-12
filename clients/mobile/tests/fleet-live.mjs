// Writes uniquely named synthetic records only to an explicitly designated local fixture.
import assert from "node:assert/strict";
import { randomUUID } from "node:crypto";
import process from "node:process";
import { DatabaseSync } from "node:sqlite";
import { ApiError, Session, apiOrigin } from "../src/session.ts";
import {
  operations,
  schema,
  acknowledged,
  canInspect,
} from "../src/inspectionQueue.ts";
import {
  acceptedTransition,
  actionFor,
  tripCommand,
} from "../src/tripActions.ts";

const env = process.env;
const origin = apiOrigin(env.FLEET_API_URL || "", true);
if (
  !["127.0.0.1", "localhost", "[::1]"].includes(new URL(origin).hostname) ||
  env.MOBILE_FIXTURE_DISPOSABLE !== "1" ||
  !env.FLEET_TENANT ||
  !env.FLEET_USER ||
  !env.FLEET_PASSWORD ||
  env.FLEET_TENANT.toLowerCase() === "root"
)
  throw Error(
    "An explicitly disposable loopback workspace and test credentials are required.",
  );

const db = new DatabaseSync(":memory:");
db.exec(schema);
const open = () =>
  operations((fn) =>
    fn({
      runAsync: async (sql, ...args) => db.prepare(sql).run(...args),
      getFirstAsync: async (sql, ...args) => db.prepare(sql).get(...args),
      getAllAsync: async (sql, ...args) => db.prepare(sql).all(...args),
    }),
  );
const session = new Session(
  origin,
  { read: async () => null, write: async () => {} },
  async () => {},
);
const request = (path, data) =>
  session.request(
    "/api/v1/" + path,
    data === undefined ? {} : { method: "POST", body: JSON.stringify(data) },
  );
const post = (body) =>
  session.request("/api/v1/fleet/inspections/offline-submissions", {
    method: "POST",
    body,
  });
const conflict = (e) => e instanceof ApiError && e.status === 409;
let stage = "sign-in";
try {
  await session.login(env.FLEET_TENANT, env.FLEET_USER, env.FLEET_PASSWORD);
  await session.access(true);
  stage = "workspace rights";
  const rights = await request("identity/permissions");
  assert.ok(
    canInspect(rights) &&
      rights.includes("Permissions.Fleet.Manage") &&
      rights.includes("Permissions.Fleet.Dispatch"),
  );
  const code = "MOB-" + randomUUID().slice(0, 8);
  const now = Date.now(),
    expiry = new Date(now + 31536000000).toISOString().slice(0, 10);
  stage = "synthetic records";
  const vehicle = await request("fleet/vehicles", {
    code,
    registration: code,
    make: "Synthetic",
    model: "Mobile QA",
    year: new Date().getUTCFullYear(),
    odometerKm: 1000,
    registrationExpiry: expiry,
    insuranceExpiry: expiry,
  });
  const driver = await request("fleet/drivers", {
    name: "Synthetic " + code,
    licenseCategories: "B",
    licenseNumber: code,
    licenseExpiry: expiry,
  });
  const granted = () =>
    request("fleet/inspections/offline-grants/" + vehicle.id, {});
  stage = "offline grant";
  const stale = await granted();
  stage = "trip setup";
  let trip = await request("fleet/trips", {
    title: code,
    origin: "Synthetic A",
    destination: "Synthetic B",
    startUtc: new Date(now - 60000).toISOString(),
    endUtc: new Date(now + 3600000).toISOString(),
  });
  const actions = [];
  session.setLanguage("ar");
  for (const expected of [
    ...(trip.status === "pending-approval" ? ["approve"] : []),
    "schedule",
    "start",
    "complete",
  ]) {
    stage = expected;
    const action = actionFor(trip.status, rights);
    assert.equal(action, expected);
    const command = tripCommand(trip, rights, {
      vehicleId: vehicle.id,
      driverId: driver.id,
      meter: action === "start" ? "١٠٠٠" : "١٠٢٥",
    });
    const result = await request(command.path, command.body);
    assert.ok(acceptedTransition(trip, action, result));
    if (action === "start")
      await assert.rejects(request(command.path, command.body), conflict);
    trip = result;
    actions.push(action);
  }
  stage = "reload completed trip";
  session.setLanguage("en");
  const read = await request("fleet/trips?status=completed&search=" + code);
  assert.equal(read.items.find((r) => r.id === trip.id)?.endOdometerKm, 1025);
  const prepare = async (grant) => {
    const operationId = randomUUID();
    await open().save({
      ...grant,
      operationId,
      vehicle: code,
      meter: "1025",
      items: [
        { label: "Synthetic check • فحص اصطناعي", result: "pass", notes: "" },
      ],
    });
    return operationId;
  };
  stage = "stale vehicle rejection";
  const old = await prepare(stale);
  await assert.rejects(post((await open().freeze(old)).body), conflict);
  await open().mark(old, "conflict");
  stage = "inspection replay";
  const id = await prepare(await granted());
  const body = (await open().freeze(id)).body;
  // Simulate a lost acknowledgement by reopening the queue before accepting a response.
  const first = await post(body);
  const reply = await post((await open().freeze(id)).body);
  assert.ok(acknowledged(reply, vehicle.id));
  assert.equal(reply.id, first.id);
  const history = await request("fleet/inspections?vehicleId=" + vehicle.id);
  assert.equal(history.totalCount, 1);
  await open().remove(id);
  assert.equal((await open().list())[0].state, "conflict");
  stage = "logout";
  await session.logout();
  assert.ok(!session.active);
  console.log(
    JSON.stringify({
      synthetic: true,
      native: false,
      actions,
      refresh: true,
      staleConflict: true,
      replayedOnce: true,
      inspectionCount: history.totalCount,
      logout: true,
    }),
  );
} catch (e) {
  console.error(
    "Mobile protocol check failed",
    stage,
    e instanceof ApiError ? e.status : e.name,
  );
  process.exitCode = 1;
} finally {
  db.close();
  if (session.active) await session.logout().catch(() => {});
}
