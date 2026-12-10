export type Assumptions = { basis: string; residual: string; first: string; last: string };

function thousandths(text: string) {
  const normalized = text.trim().replace(/[٠-٩۰-۹]/g, digit => String(digit.charCodeAt(0) % 16)).replace(/٫/g, ".");
  const parts = /^(\d{1,10})(?:\.(\d{1,3}))?$/.exec(normalized);
  if (!parts) return null;
  const value = BigInt(parts[1]) * 1000n + BigInt((parts[2] ?? "").padEnd(3, "0"));
  return value <= 1_000_000_000_000n ? value : null;
}

function day(input: string) {
  if (!/^\d{4}-\d\d-\d\d$/.test(input) || input.startsWith("0000")) return null;
  const date = new Date(input + "T00:00:00Z");
  return Number.isFinite(date.valueOf()) && date.toISOString().slice(0, 10) === input
    ? date.valueOf() / 86_400_000 : null;
}

// Straight-line v1. Round cumulative amounts to the nearest thousandth, ties up.
// Adjacent windows then reconcile to the original basis less residual exactly.
export function depreciation(input: Assumptions, from: string, to: string) {
  const basis = thousandths(input.basis), residual = thousandths(input.residual);
  const first = day(input.first), last = day(input.last), start = day(from), end = day(to);
  if (basis === null || residual === null || residual > basis) return "amounts";
  if (first === null || last === null || first > last || start === null || end === null || start > end) return "dates";
  const life = last - first + 1;
  const elapsed = (exclusive: number) => Math.max(0, Math.min(life, exclusive - first));
  const before = elapsed(start), through = elapsed(end + 1);
  const cumulative = (days: number) => ((basis - residual) * BigInt(days) + BigInt(life) / 2n) / BigInt(life);
  return {
    basis: Number(basis) / 1000, residual: Number(residual) / 1000,
    first: input.first, last: input.last, life, days: through - before,
    amount: Number(cumulative(through) - cumulative(before)) / 1000,
  };
}
