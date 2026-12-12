import assert from "node:assert/strict";
import test from "node:test";
import {
  prepare,
  maxBytes,
  checkedCount,
} from "../src/pages/fleet/fuel-card-model.ts";
import {
  page,
  reviewedPage,
  historyPage,
  decisionCountsCsv,
  review,
  options,
  command,
  verifyReceipt,
  limit,
} from "../src/pages/fleet/fuel-card-review-model.ts";
const uuid = (n) => "12345678-abcd-4000-8000-" + String(n).padStart(12, "0");
const vehicleId = uuid(1),
  evidenceId = uuid(2),
  requestId = uuid(3),
  fuelEntryId = uuid(4);
const occurredOnUtc = "2026-12-09T09:10:00.123456+00:00";
const entry = { fuelEntryId, revision: 4, alreadyLinked: false };
const raw = {
  evidenceId,
  evidenceRevision: 1,
  vehicleRevision: 2,
  latest: null,
  candidateStatus: "single",
  candidates: [entry],
};
const receipt = {
  id: uuid(5),
  sequence: 1,
  state: "matched",
  fuelEntryId,
  fuelRevision: 4,
};
test("local preview omits both references while canonical POST preserves decimal strings", () => {
  const input =
    "provider,transactionId,vehicleCode,occurredAt,amount,currency,litres,odometerKm\nSAMPLE,TX-ONE,DEMO,2026-12-09T13:10:00+04:00,2.400,OMR,10.010,";
  const { preview, body } = prepare(new TextEncoder().encode(input).buffer);
  assert.doesNotMatch(
    JSON.stringify(preview),
    /sample|TX-ONE|provider|transactionId/i,
  );
  assert.deepEqual(JSON.parse(body), [
    {
      provider: "sample",
      transactionId: "TX-ONE",
      vehicleCode: "DEMO",
      occurredAt: "2026-12-09T09:10:00.000Z",
      amount: "2.400",
      currency: "OMR",
      litres: "10.010",
      odometerKm: null,
    },
  ]);
  assert.throws(() => prepare(new Uint8Array([255]).buffer));
  assert.throws(() => prepare(new ArrayBuffer(maxBytes + 1)));
  assert.equal(checkedCount({ validated: 1 }, "validated", 1), 1);
  for (const response of [
    { validated: 1 },
    { imported: 0 },
    { imported: 1, extra: "unexpected" },
  ])
    assert.throws(() => checkedCount(response, "imported", 1));
});
test("cursor keeps microseconds and stays bound to the selected vehicle and final row", () => {
  const items = Array.from({ length: limit }, (_, i) => ({
    evidenceId: uuid(20 + i),
    occurredOnUtc,
    amount: 3.25,
    litres: 10,
    currency: "OMR",
  }));
  const next = {
    vehicleId,
    vehicleRevision: 1,
    occurredOnUtc,
    evidenceId: items.at(-1).evidenceId,
  };
  assert.deepEqual(page({ items, next }, vehicleId).next, next);
  assert.throws(() => page({ items, next }, uuid(9)));
  assert.throws(() =>
    page(
      { items, next: { ...next, occurredOnUtc: "2026-12-09T09:10:00.123Z" } },
      vehicleId,
    ),
  );
  assert.throws(() =>
    page(
      { items: [{ ...items[0], currency: "unexpected" }], next: null },
      vehicleId,
    ),
  );
});
test("explicit first match binds revisions, sequence and request. Receipts must agree", () => {
  const r = review(raw, evidenceId),
    sent = command(r, "match", requestId);
  assert.deepEqual(sent, {
    evidenceId,
    evidenceRevision: 1,
    vehicleRevision: 2,
    expectedSequence: 0,
    previousDecisionId: null,
    requestId,
    action: "match",
    reason: "verified",
    fuelEntryId,
    fuelRevision: 4,
  });
  assert.equal(verifyReceipt(receipt, sent), 1);
  for (const changed of [
    { sequence: 2 },
    { fuelRevision: 5 },
    { fuelEntryId: uuid(9) },
  ])
    assert.throws(() => verifyReceipt({ ...receipt, ...changed }, sent));
  assert.throws(() => review(raw, uuid(9)));
});
test("no suggestion, conflicts and ambiguous candidates cannot become a match", () => {
  for (const [candidateStatus, candidates] of [
    ["unmatched", []],
    ["conflict", [{ ...entry, alreadyLinked: true }]],
    ["ambiguous", [entry, { ...entry, fuelEntryId: uuid(9) }]],
  ]) {
    const r = review({ ...raw, candidateStatus, candidates }, evidenceId);
    assert.deepEqual(options(r), ["duplicate", "unrelated", "disputed"]);
    assert.throws(() => command(r, "match", requestId));
    const reject = command(r, "duplicate", requestId);
    assert.equal(reject.fuelEntryId, null);
    assert.equal(reject.reason, "duplicate");
  }
});
test("reopening, undoing and correcting append to the reviewed head", () => {
  const linked = review(
    {
      ...raw,
      latest: receipt,
      candidates: [{ ...entry, alreadyLinked: true }],
    },
    evidenceId,
  );
  assert.deepEqual(options(linked), ["wrong", "disputeLink"]);
  const undo = command(linked, "wrong", requestId);
  assert.equal(undo.previousDecisionId, receipt.id);
  assert.equal(undo.expectedSequence, 1);
  assert.equal(undo.fuelEntryId, null);
  const alternate = review(
    {
      ...raw,
      latest: receipt,
      candidates: [{ ...entry, fuelEntryId: uuid(9) }],
    },
    evidenceId,
  );
  assert.equal(command(alternate, "replace", requestId).fuelEntryId, uuid(9));
  const rejected = review(
    {
      ...raw,
      latest: {
        ...receipt,
        state: "rejected",
        fuelEntryId: null,
        fuelRevision: null,
      },
    },
    evidenceId,
  );
  assert.deepEqual(options(rejected), ["reopen"]);
  assert.equal(command(rejected, "reopen", requestId).reason, "reopen");
});

test("review export includes only fixed current-page disposition counts", () => {
  const row = {
    evidenceId, occurredOnUtc, amount: 17.125, litres: 5, currency: "OMR",
    sequence: 2, state: "matched", provider: "ignored", reviewerId: uuid(99),
  };
  const items = [row, { ...row, evidenceId: uuid(6), state: "rejected" }];
  const displayed = reviewedPage({ items, next: null }, vehicleId);
  assert.equal("provider" in displayed.items[0], false);
  assert.equal("reviewerId" in displayed.items[0], false);
  assert.equal(
    decisionCountsCsv(displayed, reviewedPage({ items }, vehicleId)),
    "currentDecision,pageCount\r\nmatched,1\r\nrejected,1\r\nunmatched,0\r\n",
  );
  for (const change of [{ sequence: 3 }, { state: "unmatched" }, { evidenceId: uuid(9) }]) {
    const current = reviewedPage({ items: [{ ...row, ...change }, items[1]] }, vehicleId);
    assert.throws(() => decisionCountsCsv(displayed, current));
  }
  for (const change of [{ state: "unknown" }, { sequence: 0 }, { sequence: null }])
    assert.throws(() => reviewedPage({ items: [{ ...row, ...change }] }, vehicleId));
  const empty = reviewedPage({ items: [] }, vehicleId);
  assert.throws(() => decisionCountsCsv(empty, empty));
});

test("maps eight unique local headers without carrying source headers in the payload", () => {
  const names = ["مصدر", "Transaction ref", "Vehicle", "When", "Cost", "ISO", "Volume", "Mileage"];
  const file = new TextEncoder().encode(
    [...names].reverse().join(",") + "\n,12,OMR,3.125,2026-12-09T13:10:00+04:00,CAR,DEMO-ONE,source",
  ).buffer;
  const mapped = prepare(file, names);
  assert.equal(mapped.preview[0].vehicleCode, "CAR");
  assert.equal(mapped.preview[0].amount, "3.125");
  assert.equal(mapped.preview[0].odometerKm, null);
  assert.doesNotMatch(mapped.body, /مصدر|Transaction ref|Mileage/);
  assert.throws(() => prepare(file, [...names.slice(1), names[1]]));
  assert.throws(() => prepare(file, names.slice(1)));
  const forbidden = names.map(n => n === "Transaction ref" ? "card number" : n);
  assert.throws(() => prepare(new TextEncoder().encode(forbidden.join(",") + "\nprivate").buffer, forbidden));
});

test("closed review history hides identity and forbids stale or malformed pages", () => {
  const row = { sequence: 1, action: "reject", reason: "disputed", state: "rejected",
    reviewedOnUtc: occurredOnUtc, reviewerId: uuid(99), transactionId: "private" };
  const shown = historyPage({ items: [row] }, 1);
  assert.deepEqual(shown.items, [{ sequence: 1, choice: "disputed", reviewedOnUtc: occurredOnUtc }]);
  assert.throws(() => historyPage({ items: [row] }, 2));
  assert.throws(() => historyPage({ items: [{ ...row, action: "correct" }] }, 1));
  assert.throws(() => historyPage({ items: [row], beforeSequence: 1 }, 1));
  const items = Array.from({ length: limit }, (_, i) => ({ ...row, sequence: limit + 1 - i }));
  assert.equal(historyPage({ items, beforeSequence: 2 }, limit + 1).beforeSequence, 2);
});
