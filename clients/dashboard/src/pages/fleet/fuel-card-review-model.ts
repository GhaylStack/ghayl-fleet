// Validate values before display or reuse in commands. Never echo arbitrary server strings.
function check(ok: unknown): asserts ok {
  if (!ok) throw Error();
}
function object(value: unknown) {
  check(value && typeof value === "object" && !Array.isArray(value));
  return value as Record<string, unknown>;
}
function id(v: unknown) {
  check(
    typeof v === "string" &&
      /^[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}$/i.test(v) &&
      !/^[0-]+$/.test(v),
  );
  return v;
}
function revision(v: unknown) {
  check(typeof v === "number" && Number.isSafeInteger(v) && v > 0);
  return v;
}
function quantity(v: unknown, min: number) {
  check(typeof v === "number" && Number.isFinite(v) && v >= min);
  return v;
}
function time(v: unknown) {
  check(
    typeof v === "string" &&
      /^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d(?:\.\d{1,6})?(?:Z|\+00:00)$/.test(v) &&
      Number.isFinite(Date.parse(v)),
  );
  return v;
}
export const limit = 20;
export function page(value: unknown, vehicleId: string) {
  const p = object(value);
  check(Array.isArray(p.items) && p.items.length <= limit);
  const items = p.items.map((x) => {
    const r = object(x);
    check(typeof r.currency === "string" && /^[A-Z]{3}$/.test(r.currency));
    return {
      evidenceId: id(r.evidenceId),
      occurredOnUtc: time(r.occurredOnUtc),
      litres: quantity(r.litres, 0.001),
      amount: quantity(r.amount, 0),
      currency: r.currency,
    };
  });
  check(new Set(items.map((x) => x.evidenceId)).size === items.length);
  if (p.next == null) return { items, next: null };
  const n = object(p.next),
    last = items.at(-1);
  check(
    items.length === limit &&
      last &&
      n.vehicleId === vehicleId &&
      n.evidenceId === last.evidenceId &&
      n.occurredOnUtc === last.occurredOnUtc,
  );
  // Preserve the exact wire timestamp, including PostgreSQL microseconds.
  return {
    items,
    next: {
      vehicleId: id(n.vehicleId),
      vehicleRevision: revision(n.vehicleRevision),
      occurredOnUtc: time(n.occurredOnUtc),
      evidenceId: id(n.evidenceId),
    },
  };
}
type DecisionState = "matched" | "unmatched" | "rejected";
function disposition(value: unknown): DecisionState {
  check(value === "matched" || value === "unmatched" || value === "rejected");
  return value;
}

export function reviewedPage(value: unknown, vehicleId: string) {
  const parsed = page(value, vehicleId);
  const rows = object(value).items;
  check(Array.isArray(rows));
  return {
    ...parsed,
    items: parsed.items.map((item, index) => {
      const row = object(rows[index]);
      return { ...item, state: disposition(row.state), sequence: revision(row.sequence) };
    }),
  };
}

// Both inputs have passed reviewedPage. No server strings, identifiers or
// financial amounts enter the file. A changed page requires a fresh selection.
export function decisionCountsCsv(
  displayed: ReturnType<typeof reviewedPage>,
  current: ReturnType<typeof reviewedPage>,
) {
  check(current.items.length > 0 && JSON.stringify(displayed) === JSON.stringify(current));
  const counts: Record<DecisionState, number> = { matched: 0, rejected: 0, unmatched: 0 };
  for (const item of current.items) counts[disposition(item.state)]++;
  return [
    "currentDecision,pageCount",
    ...Object.entries(counts).map(([state, count]) => state + "," + count),
  ].join("\r\n") + "\r\n";
}

function receipt(value: unknown): {
  id: string;
  sequence: number;
  state: "matched" | "unmatched" | "rejected";
  fuelEntryId: string | null;
  fuelRevision: number | null;
} {
  const r = object(value),
    state = disposition(r.state);
  const fuelEntryId = r.fuelEntryId == null ? null : id(r.fuelEntryId),
    fuelRevision = r.fuelRevision == null ? null : revision(r.fuelRevision);
  check(
    (state === "matched") === (fuelEntryId !== null) &&
      (fuelEntryId === null) === (fuelRevision === null),
  );
  return {
    id: id(r.id),
    sequence: revision(r.sequence),
    state,
    fuelEntryId,
    fuelRevision,
  };
}
export function review(value: unknown, evidenceId: string) {
  const r = object(value);
  check(
    id(r.evidenceId) === evidenceId &&
      Array.isArray(r.candidates) &&
      r.candidates.length <= 2,
  );
  const latest = r.latest == null ? null : receipt(r.latest);
  const candidates = r.candidates.map((x) => {
    const c = object(x);
    check(typeof c.alreadyLinked === "boolean");
    return {
      fuelEntryId: id(c.fuelEntryId),
      revision: revision(c.revision),
      alreadyLinked: c.alreadyLinked,
    };
  });
  const candidate = candidates[0];
  const status =
    candidates.length > 1
      ? "ambiguous"
      : !candidate
        ? "unmatched"
        : candidate.alreadyLinked &&
            candidate.fuelEntryId !== latest?.fuelEntryId
          ? "conflict"
          : "single";
  check(status === r.candidateStatus);
  const available =
    status === "single" &&
    !candidate.alreadyLinked &&
    candidate.fuelEntryId !== latest?.fuelEntryId
      ? candidate
      : null;
  return {
    evidenceId,
    evidenceRevision: revision(r.evidenceRevision),
    vehicleRevision: revision(r.vehicleRevision),
    latest,
    status,
    available,
  };
}
type Review = ReturnType<typeof review>;
export const decisions = {
  match: ["match", "verified", "matched"],
  duplicate: ["reject", "duplicate", "rejected"],
  unrelated: ["reject", "unrelated", "rejected"],
  disputed: ["reject", "disputed", "rejected"],
  wrong: ["unmatch", "wrong-link", "unmatched"],
  disputeLink: ["unmatch", "disputed", "unmatched"],
  replace: ["correct", "wrong-link", "matched"],
  reopen: ["correct", "reopen", "unmatched"],
} as const;
export type Choice = keyof typeof decisions;
export function historyPage(value: unknown, newest: number) {
  const p = object(value);
  check(Array.isArray(p.items) && p.items.length === Math.min(newest, limit));
  const items = p.items.map((x, index) => {
    const r = object(x);
    const choice = (Object.keys(decisions) as Choice[]).find(key => {
      const [action, reason, state] = decisions[key];
      return r.action === action && r.reason === reason && r.state === state;
    });
    check(choice && revision(r.sequence) === newest - index);
    return { sequence: newest - index, choice, reviewedOnUtc: time(r.reviewedOnUtc) };
  });
  const beforeSequence = newest > limit ? newest - limit + 1 : null;
  check((p.beforeSequence ?? null) === beforeSequence);
  return { items, beforeSequence };
}

export function options(r: Review): Choice[] {
  switch (r.latest?.state) {
    case "matched":
      return r.available
        ? ["wrong", "disputeLink", "replace"]
        : ["wrong", "disputeLink"];
    case "rejected":
      return ["reopen"];
    default:
      return [
        ...(r.available ? ["match" as const] : []),
        "duplicate",
        "unrelated",
        "disputed",
      ];
  }
}
export function command(r: Review, choice: Choice, requestId: string) {
  check(options(r).includes(choice));
  const [action, reason, state] = decisions[choice],
    link = state === "matched" ? r.available : null;
  check(state !== "matched" || link);
  return {
    evidenceId: r.evidenceId,
    evidenceRevision: r.evidenceRevision,
    vehicleRevision: r.vehicleRevision,
    expectedSequence: r.latest?.sequence ?? 0,
    previousDecisionId: r.latest?.id ?? null,
    requestId: id(requestId),
    action,
    reason,
    fuelEntryId: link?.fuelEntryId ?? null,
    fuelRevision: link?.revision ?? null,
  };
}
export function verifyReceipt(
  value: unknown,
  sent: ReturnType<typeof command>,
) {
  const r = receipt(value);
  const state = Object.values(decisions).find(
    ([a, b]) => a === sent.action && b === sent.reason,
  )?.[2];
  check(
    r.state === state &&
      r.sequence === sent.expectedSequence + 1 &&
      r.fuelEntryId === sent.fuelEntryId &&
      r.fuelRevision === sent.fuelRevision,
  );
  return r.sequence;
}
