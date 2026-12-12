import test from "node:test";
import assert from "node:assert/strict";
import { DatabaseSync } from "node:sqlite";
import {
  mayOpen,
  encryptedHeader,
  operations,
  schema,
  requireCipher,
  sameScope,
  submission,
  rejection,
  acknowledged,
} from "../src/inspectionQueue.ts";

test("orphaned keys, missing keys, offline creation and plaintext headers fail closed", () => {
  assert.equal(mayOpen(true, false, "u"), false);
  assert.equal(mayOpen(false, true, "u"), false);
  assert.equal(mayOpen(false, false), false);
  assert.ok(mayOpen(false, false, "u"));
  assert.ok(mayOpen(true, true));
  for (const header of ["", "bad", "U1FMaXRlIGZvcm1hdCAzAA==\n"])
    assert.equal(encryptedHeader(header), false);
  assert.ok(encryptedHeader("AAECAwQFBgcICQoLDA0ODw=="));
});
const draft = {
  operationId: "synthetic-op",
  vehicleId: "synthetic-vehicle",
  vehicle: "Example",
  expectedVehicleRevision: 7,
  captureGrant: "synthetic-grant",
  meter: "120.125",
  items: [{ label: "Brakes", result: "fail", notes: "Driver's check • فحص" }],
};

test("cipher gate rejects missing, blank and failing probes", async () => {
  for (const result of [null, {}, { cipher_version: " " }])
    await assert.rejects(requireCipher(async () => result));
  await assert.rejects(
    requireCipher(async () => {
      throw Error();
    }),
  );
  await requireCipher(async () => ({ cipher_version: "synthetic" }));
});
test("unlock requires the same origin, tenant, session, unexpired lease and online actor", () => {
  const saved = {
    origin: "https://example.invalid",
    tenant: "a",
    session: "s",
    actor: "u",
  };
  const current = { ...saved, expires: "2099-01-01T00:00:00Z" };
  assert.ok(sameScope(saved, current));
  assert.ok(sameScope(saved, { ...current, actor: undefined }));
  for (const patch of [
    { origin: "other" },
    { tenant: "b" },
    { session: "new" },
    { actor: "v" },
    { expires: "invalid" },
    { expires: "2000-01-01" },
  ])
    assert.equal(sameScope(saved, { ...current, ...patch }), false);
});
test("incomplete drafts remain local and failed checks always request repair and a block", () => {
  for (const patch of [
    { meter: "" },
    { meter: "1e3" },
    { items: [] },
    { items: [{ ...draft.items[0], notes: " " }] },
    { items: [{ ...draft.items[0], result: "not-applicable" }] },
  ])
    assert.equal(submission({ ...draft, ...patch }), null);
  const p = JSON.parse(submission(draft));
  assert.equal(p.inspection.odometerKm, 120.125);
  assert.ok(p.inspection.blocksOperation && p.inspection.createWorkOrder);
  assert.equal(p.expectedVehicleRevision, 7);
});
test("synthetic in-memory SQLite exercises production queue SQL across client recreation, ambiguous retry, conflict and removal", async (t) => {
  const db = new DatabaseSync(":memory:");
  t.after(() => db.close());
  db.exec(schema);
  const adapter = {
    runAsync: async (q, ...p) => db.prepare(q).run(...p),
    getFirstAsync: async (q, ...p) => db.prepare(q).get(...p),
    getAllAsync: async (q, ...p) => db.prepare(q).all(...p),
  };
  const open = () => operations((fn) => fn(adapter));
  const a = open(),
    id = draft.operationId;
  await a.save({ ...draft, meter: "" });
  await assert.rejects(a.freeze(id));
  await a.save(draft);
  const first = await a.freeze(id);
  assert.equal(first.body, submission(draft));
  const b = open();
  assert.equal((await b.list())[0].state, "pending");
  await assert.rejects(b.save({ ...draft, meter: "999" }));
  for (const [status, state] of [
    [undefined, "pending"],
    [503, "pending"],
    [401, "pending"],
    [403, "denied"],
    [404, "denied"],
    [409, "conflict"],
    [400, "invalid"],
  ]) {
    assert.equal(rejection(status), state);
    await b.mark(id, state);
    assert.equal((await b.list())[0].state, state);
    assert.deepEqual(await b.freeze(id), first);
  }
  await b.remove(id);
  assert.deepEqual(await b.list(), []);
  await assert.rejects(b.freeze(id));
});
test("only a matching inspection acknowledgment can remove a submitted item", () => {
  const reply = {
    id: "12345678-1234-1234-1234-123456789012",
    vehicleId: draft.vehicleId,
  };
  assert.ok(acknowledged(reply, draft.vehicleId));
  for (const value of [
    null,
    {},
    { ...reply, id: "" },
    { ...reply, vehicleId: "other" },
  ])
    assert.equal(acknowledged(value, draft.vehicleId), false);
});

test("explicit vehicle revocation erases all affected drafts without deleting another vehicle", async (t) => {
  const db = new DatabaseSync(":memory:");
  t.after(() => db.close());
  db.exec(schema);
  const adapter = {
    runAsync: async (q, ...p) => db.prepare(q).run(...p),
    getFirstAsync: async (q, ...p) => db.prepare(q).get(...p),
    getAllAsync: async (q, ...p) => db.prepare(q).all(...p),
  };
  const queue = operations((fn) => fn(adapter));
  await queue.save(draft);
  await queue.freeze(draft.operationId);
  await queue.save({ ...draft, operationId: "second" });
  await queue.save({ ...draft, operationId: "own", vehicleId: "other" });
  await queue.revoke(draft.vehicleId);
  assert.deepEqual(
    (await queue.list()).map((r) => r.id),
    ["own"],
  );
  await assert.rejects(queue.freeze(draft.operationId));
});
test("online inspection access requires both rights and the supported reading range", async () => {
  const { canInspect } = await import("../src/inspectionQueue.ts");
  const view = "Permissions.Fleet.View",
    maintain = "Permissions.Fleet.Maintain";
  assert.ok(canInspect([view, maintain]));
  assert.equal(canInspect([view]), false);
  assert.equal(canInspect([maintain]), false);
  assert.equal(submission({ ...draft, meter: "100000000.001" }), null);
});
