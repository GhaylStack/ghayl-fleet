import test from "node:test";
import assert from "node:assert/strict";
import {
  actionFor,
  acceptedTransition,
  meterText,
  tripCommand,
} from "../src/tripActions.ts";
const view = "Permissions.Fleet.View",
  approve = "Permissions.Fleet.Approve",
  dispatch = "Permissions.Fleet.Dispatch";
const operator = [view, dispatch];
const trip = { id: "synthetic", revision: 7, status: "scheduled" };

test("trip actions need view and the action-specific grant, and respect the trip state", () => {
  for (const status of [
    "pending-approval",
    "approved",
    "scheduled",
    "in-progress",
  ]) {
    assert.equal(actionFor(status, [view]), null);
    assert.equal(actionFor(status, [dispatch, approve]), null);
  }
  assert.equal(actionFor("pending-approval", operator), null);
  assert.equal(actionFor("approved", [view, approve]), null);
  assert.equal(actionFor("pending-approval", [view, approve]), "approve");
  assert.equal(actionFor("approved", operator), "schedule");
  assert.equal(actionFor("scheduled", operator), "start");
  assert.equal(actionFor("in-progress", operator), "complete");
  for (const s of ["completed", "cancelled", "unknown"])
    assert.equal(actionFor(s, [...operator, approve]), null);
});
test("the trip command sends only the authorized fields and original revision", () => {
  const pending = { ...trip, status: "pending-approval" },
    ready = { ...trip, status: "approved" };
  assert.deepEqual(tripCommand(pending, [view, approve], { meter: "6" }).body, {
    revision: 7,
  });
  assert.equal(tripCommand(ready, operator), null);
  assert.equal(
    tripCommand({ ...trip, revision: 0 }, operator, { meter: "9" }),
    null,
  );
  assert.deepEqual(
    tripCommand(ready, operator, { vehicleId: "v", driverId: "d", meter: "6" }),
    {
      path: "fleet/trips/synthetic/schedule",
      body: { revision: 7, vehicleId: "v", driverId: "d" },
    },
  );
  assert.deepEqual(
    tripCommand(trip, operator, { meter: "١٢٣٫٥", driverId: "d" }),
    {
      path: "fleet/trips/synthetic/start",
      body: { revision: 7, odometerKm: 123.5 },
    },
  );
  assert.equal(meterText("۱۲,۳"), "12.3");
});
test("the return reading cannot decrease, use exponent notation or exceed the contract", () => {
  const started = { ...trip, status: "in-progress", startOdometerKm: 10 };
  for (const meter of ["9.9", "-11", "1e4", "", "100000001", "١٠٫١٢٣٤"])
    assert.equal(tripCommand(started, operator, { meter }), null);
  assert.deepEqual(tripCommand(started, operator, { meter: "10" }).body, {
    revision: 7,
    odometerKm: 10,
  });
});
test("only a matching server state with an advanced revision confirms an action", () => {
  const reply = { ...trip, revision: 8, status: "in-progress" };
  assert.ok(acceptedTransition(trip, "start", reply));
  for (const patch of [
    { revision: 7 },
    { status: "approved" },
    { id: "other" },
  ])
    assert.equal(
      acceptedTransition(trip, "start", { ...reply, ...patch }),
      false,
    );
});
