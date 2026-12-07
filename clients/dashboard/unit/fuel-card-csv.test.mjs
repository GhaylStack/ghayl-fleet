import assert from "node:assert/strict";
import test from "node:test";
import { FuelCardCsvError, parseFuelCardCsv } from "../src/pages/fleet/fuel-card-csv.ts";

const header = "provider,transactionId,vehicleCode,occurredAt,amount,currency,litres,odometerKm";
const row = ["DEMO", "TX-001", "مركبة-01", "2026-12-05T14:30:00+04:00", "3.250", "OMR", "12.345", "10000.001"];
const csv = (...rows) => [header, ...rows.map(fields => fields.join(","))].join("\r\n");
const changed = (index, value) => row.map((field, i) => i === index ? value : field);
const fails = (text, code, field, index) => assert.throws(() => parseFuelCardCsv(text), error =>
  error instanceof FuelCardCsvError && error.code === code && error.field === field && error.row === index);

test("canonical rows preserve exact decimals, Unicode code and explicit UTC conversion", () => {
  assert.deepEqual(parseFuelCardCsv("\uFEFF" + csv(row)), [{ provider: "demo", transactionId: "TX-001", vehicleCode: "مركبة-01", occurredAt: "2026-12-05T10:30:00.000Z", amount: "3.250", currency: "OMR", litres: "12.345", odometerKm: "10000.001" }]);
});
test("column order and standard CSV quotes are supported", () => {
  assert.equal(parseFuelCardCsv(header.split(",").reverse().join(",") + "\n" + [...row].reverse().map(value => '"' + value + '"').join(","))[0].transactionId, "TX-001");
});
test("optional odometer and zero-valued cost do not imply zero mileage", () => {
  const value = parseFuelCardCsv(csv(row.map((field, i) => i === 4 ? "0" : i === 7 ? "" : field)))[0];
  assert.equal(value.amount, "0"); assert.equal(value.odometerKm, null);
});
test("same external transaction is rejected within normalized provider", () => fails(csv(row, changed(0, "demo")), "duplicate", "transactionId", 2));
test("different providers can use the same transaction ID", () => assert.equal(parseFuelCardCsv(csv(row, changed(0, "other"))).length, 2));
test("an extra card-number column is rejected without echoing data", () => fails(header + ",cardNumber\n" + row.join(",") + ",1111111111111111", "headers"));
test("missing or repeated columns fail closed", () => {
  fails(header.replace("currency", "amount") + "\n" + row.join(","), "headers");
  fails(header.replace(",odometerKm", "") + "\n" + row.join(","), "headers");
});
test("empty, oversized, ragged and malformed batches fail closed", () => {
  fails(header, "rows"); fails("x".repeat(1024 * 1024 + 1), "size");
  fails(csv(...Array.from({ length: 501 }, (_, i) => changed(1, "TX-" + i))), "rows");
  fails(csv(row.slice(0, 7)), "rows", undefined, 1);
  fails(csv(changed(1, '"unclosed')), "csv");
});
for (const [index, field, invalid] of [
  [0, "provider", "https://example.test"], [1, "transactionId", "1111-1111-1111-1111"],
  [1, "transactionId", "=SUM(1)"], [2, "vehicleCode", "1111111111111111"],
  [3, "occurredAt", "2026-02-30T12:00:00Z"], [3, "occurredAt", "2026-12-05T24:00:00Z"],
  [3, "occurredAt", "2026-12-05T12:00:00"], [3, "occurredAt", "2026-12-05T12:00:00+14:30"],
  [3, "occurredAt", "2026-12-05T12:00:00-00:00"], [4, "amount", "3.2501"],
  [4, "amount", "1e2"], [4, "amount", "-1"], [4, "amount", "1000000001"],
  [5, "currency", "omr"], [6, "litres", "0"], [6, "litres", "100001"], [7, "odometerKm", "-1"],
]) {
  test("reject " + field + ": " + invalid, () => fails(csv(changed(index, invalid)), "field", field, 1));
}
test("diagnostics never contain rejected transaction contents", () => {
  const marker = "SYNTHETIC-SECRET-1111111111111111";
  assert.throws(() => parseFuelCardCsv(csv(changed(1, marker))), error =>
    error instanceof FuelCardCsvError && !JSON.stringify(error).includes(marker) && !String(error).includes(marker));
});

// Server-owned lexical contract: never silently clean a rejected identifier or
// amount before submission. The future server still owns time and currency checks.
for (const [index, field, invalid] of [
  [0, "provider", "KELVIN"], [0, "provider", "111111-111111"],
  [1, "transactionId", "1111--1111--1111"], [1, "transactionId", "TX1111A1111B1111"],
  [2, "vehicleCode", "١١١١--١١١١--١١١١"], [2, "vehicleCode", "CAR𐐀"],
  [2, "vehicleCode", "CAR\u200B1"], [2, "vehicleCode", "A".repeat(51)],
  [0, "provider", " DEMO"], [1, "transactionId", "TX-001 "],
  [2, "vehicleCode", " CAR1"], [3, "occurredAt", "2026-12-05T14:30:00+04:00 "],
  [4, "amount", " 3.250"], [5, "currency", "OMR "],
  [6, "litres", "12.345 "], [7, "odometerKm", " "],
  [1, "transactionId", '"TX-001\n"'], [4, "amount", '"3.250\n"'],
  [3, "occurredAt", "1900-01-01T00:00:00+04:00"],
  [3, "occurredAt", "9999-12-31T23:59:59-01:00"],
  [4, "amount", "01"], [3, "occurredAt", "2026-12-05T12:00:00+04:60"],
]) {
  test("server lexical parity rejects " + field + ": " + invalid, () => fails(csv(changed(index, invalid)), "field", field, 1));
}
test("eleven scattered digits are allowed but opaque reference case is preserved", () => {
  const first = changed(1, "TX1234-A1234-B123");
  const second = first.map((value, i) => i === 1 ? value.toLowerCase() : value);
  assert.deepEqual(parseFuelCardCsv(csv(first, second)).map(value => value.transactionId), [first[1], second[1]]);
});
