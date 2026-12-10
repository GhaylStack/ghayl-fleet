import assert from "node:assert/strict";
import test from "node:test";
import {
  coordinate,
  orderedStops,
  readPreview,
} from "../src/pages/fleet/trip-route-model.ts";

test("both numeral systems, signed limits and explicit order survive without inferred stops", () => {
  const a = { latitude: "−٩٠", longitude: "۱۸۰٫۰۰" };
  const b = { latitude: ".5", longitude: "0" };
  assert.deepEqual(orderedStops([a, b]), [
    { latitude: -90, longitude: 180 },
    { latitude: 0.5, longitude: 0 },
  ]);
  for (const bad of ["", " ", "1e2", "1,2", "90.00000001", ".000000001", "NaN"])
    assert.equal(coordinate(bad, 90), null);
  assert.equal(orderedStops([a]), null);
  assert.equal(orderedStops(Array(20).fill(a)).length, 20);
  assert.equal(orderedStops(Array(21).fill(a)), null);
  assert.equal(orderedStops([a, { ...b, longitude: "181" }]), null);
});

test("only complete attributed driving results expose measurements, including zero", () => {
  const result = {
    status: "ok",
    profile: "driving",
    distanceMetres: 0,
    durationSeconds: 0,
    datasetRevision: "fixture",
    attribution: "Example credit",
  };
  assert.deepEqual(readPreview(result), result);
  for (const patch of [
    { profile: "walking" },
    { distanceMetres: null },
    { durationSeconds: -1 },
    { durationSeconds: Infinity },
    { datasetRevision: " " },
    { attribution: "" },
    { status: "unknown" },
  ])
    assert.deepEqual(readPreview({ ...result, ...patch }), {
      status: "unavailable",
    });
  for (const status of ["invalid-stops", "no-route", "unavailable"])
    assert.deepEqual(readPreview({ ...result, status }), { status });
});
