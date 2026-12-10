import assert from "node:assert/strict";
import test from "node:test";
import { depreciation } from "../src/pages/fleet/depreciation.ts";

const input = { basis: "١٠٠٫٠٠١", residual: "۱۰۰", first: "2024-02-28", last: "2024-03-01" };
const estimate = (changes = {}, from = input.first, to = input.last) => depreciation({ ...input, ...changes }, from, to);

test("inclusive leap days and Arabic digits preserve the full depreciable amount across adjacent windows", () => {
  assert.deepEqual(estimate(), { ...input, basis: 100.001, residual: 100, life: 3, days: 3, amount: 0.001 });
  const amounts = ["2024-02-28", "2024-02-29", "2024-03-01"].map(date => estimate({}, date, date).amount);
  assert.deepEqual(amounts, [0, 0.001, 0]);
});

test("missing or invalid assumptions cannot produce a fictitious zero", () => {
  for (const basis of ["", "-1", "1e5", "100.0001", "1000000000.001", "99", "1,000"])
    assert.equal(estimate({ basis }), "amounts");
  assert.equal(estimate({ residual: "" }), "amounts");
  for (const first of ["", "2023-02-29", "2024-03-02", "2024-01-01T00:00Z"])
    assert.equal(estimate({ first }), "dates");
  assert.equal(estimate({}, input.last, input.first), "dates");
});

test("explicit zero, equal residual, no overlap, single day and boundary rounding stay distinct", () => {
  assert.equal(estimate({ basis: "0", residual: "0" }).amount, 0);
  assert.equal(estimate({ basis: "100" }).amount, 0);
  for (const date of ["2024-02-27", "2024-03-02"]) {
    assert.equal(estimate({}, date, date).days, 0);
    assert.equal(estimate({}, date, date).amount, 0);
  }
  assert.equal(estimate({ first: input.last, basis: "1000000000" }).amount, 999999900);
  assert.equal(estimate({ first: "2024-02-29" }, "2020-01-01", "2024-02-29").amount, 0.001);
});
