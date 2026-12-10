import assert from "node:assert/strict";
import test from "node:test";
import { chargingCsvRows, chargingCsvTemplate } from "../src/pages/fleet/charging-csv.ts";

const row = '8f736924-3391-4328-8390-bb1ed5c9b682,2026-01-20T14:00:00.123456+04:00,2026-01-20T15:30+04:00,12.345,0,"Depot, north"';

test("keeps the explicit transaction, original offset, decimal energy and free cost", () => {
  const [request] = chargingCsvRows(chargingCsvTemplate + row, "vehicle-a", "OMR");
  assert.deepEqual(request, {
    vehicleId: "vehicle-a", transactionId: "8f736924-3391-4328-8390-bb1ed5c9b682",
    startedOnUtc: "2026-01-20T14:00:00.123456+04:00", endedOnUtc: "2026-01-20T15:30:00+04:00",
    energyKwh: 12.345, totalCost: 0, currency: "OMR", location: "Depot, north",
  });
});

test("rejects duplicates, missing offsets, unknown columns and missing costs", () => {
  for (const csv of [
    chargingCsvTemplate + row + "\n" + row.toUpperCase(),
    chargingCsvTemplate + row.replaceAll("+04:00", ""),
    chargingCsvTemplate.replace("location", "card") + row,
    chargingCsvTemplate + row.replace(",0,", ",,"),
  ]) assert.throws(() => chargingCsvRows(csv, "vehicle-a", "OMR"));
});
