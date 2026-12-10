import assert from "node:assert/strict";
import test from "node:test";
import { chargingDecimal, chargingDraft, chargingRequest, chargingTime, originalTime } from "../src/pages/fleet/charging-model.ts";

const draft = {
  ...chargingDraft(), vehicleId: "vehicle", start: "2026-02-01 09:10+04:00",
  end: "2026-02-01 09:40+04:00", energy: "١٢٫٣٤٥", cost: "0", location: "  ",
};

test("decimal boundary accepts Arabic digits and rejects missing, rounded or out-of-range values", () => {
  assert.equal(chargingDecimal("۱۲٫۳۴۵"), 12.345);
  assert.equal(chargingDecimal("1000000000"), 1e9);
  for (const invalid of ["", " ", "-1", "1e2", "1,2", ".0012", "0.0001", "1000000000.001"])
    assert.equal(chargingDecimal(invalid), null);
  for (const patch of [{ cost: "" }, { energy: "0" }, { energy: "-1" }])
    assert.equal(chargingRequest({ ...draft, ...patch }, "OMR", "tx"), "amounts");
});

test("create retries preserve identity, offsets, zero cost and separate kWh", () => {
  const body = chargingRequest(draft, "OMR", "tx");
  assert.deepEqual(body, {
    vehicleId: "vehicle", transactionId: "tx", startedOnUtc: "2026-02-01T09:10:00+04:00",
    endedOnUtc: "2026-02-01T09:40:00+04:00", energyKwh: 12.345, totalCost: 0,
    currency: "OMR", location: null,
  });
  assert.deepEqual(chargingRequest(draft, "OMR", "tx"), body);
  assert.equal(chargingRequest({ ...draft, vehicleId: "" }, "OMR", "tx"), "vehicle");
});

test("correction carries the captured revision and reason without create-only identifiers", () => {
  assert.equal(chargingRequest(draft, "OMR", "tx", 8), "reasonRequired");
  const body = chargingRequest({ ...draft, reason: "  Meter correction  " }, "OMR", "tx", 8);
  assert.equal(body.expectedRevision, 8);
  assert.equal(body.reason, "Meter correction");
  assert.ok(!("vehicleId" in body || "transactionId" in body));
});

test("original offsets and microseconds survive editing across midnight", () => {
  assert.equal(originalTime("2026-01-01T00:15:00.123456Z", -210), "2025-12-31T20:45:00.123456-03:30");
  const start = "2026-02-01T03:30:00.000001+02:00";
  const end = "2026-02-01T02:30:00.000002+01:00";
  assert.equal(chargingTime(end).micros - chargingTime(start).micros, 1n);
  assert.equal(chargingRequest({ ...draft, start: end, end: start }, "OMR", "tx"), "period");
  assert.equal(chargingTime("٢٠٢٦-٠٢-٠١ ٠٩:١٠+٠٤:٠٠").iso, "2026-02-01T09:10:00+04:00");
  for (const invalid of ["2026-02-30T00:00Z", "2026-02-01T00:00", "2026-02-01T00:00+14:01"])
    assert.equal(chargingTime(invalid), null);
});
