export type ChargingValues = {
  startedOnUtc: string;
  endedOnUtc: string;
  startOffsetMinutes: number;
  endOffsetMinutes: number;
  energyKwh: number;
  totalCost: number;
  currency: string;
  location: string | null;
  revision: number;
};

export type ChargingEvent = ChargingValues & {
  id: string;
  vehicleId: string;
  unitId: string | null;
  transactionId: string;
  source: string;
};

export type ChargingRevision = ChargingValues & {
  eventId: string;
  reason: string | null;
  recordedBy: string | null;
  recordedOnUtc: string;
};

export type ChargingDraft = {
  vehicleId: string;
  start: string;
  end: string;
  energy: string;
  cost: string;
  location: string;
  reason: string;
};

export function latinDigits(value: string) {
  return value.replace(/[٠-٩۰-۹]/g, digit => String(digit.charCodeAt(0) % 16)).replace(/٫/g, ".");
}

// Three fractional digits and the server's upper bound fit within the safe
// decimal round-trip range for JSON numbers. Never round user input to fit.
export function chargingDecimal(text: string) {
  const value = latinDigits(text.trim());
  if (!/^\d+(?:\.\d{1,3})?$/.test(value)) return null;
  const number = Number(value);
  return number <= 1_000_000_000 ? number : null;
}

export function offsetText(minutes: number) {
  const absolute = Math.abs(minutes);
  return (minutes < 0 ? "-" : "+") + String(Math.floor(absolute / 60)).padStart(2, "0")
    + ":" + String(absolute % 60).padStart(2, "0");
}

// Recover the original wall clock without losing PostgreSQL microseconds.
export function originalTime(utc: string, offset: number) {
  const wall = new Date(Date.parse(utc) + offset * 60_000).toISOString().slice(0, 19);
  return wall + (utc.match(/\.\d+/)?.[0] ?? "") + offsetText(offset);
}

export function deviceTime(now: Date) {
  return originalTime(now.toISOString().slice(0, 19) + "Z", -now.getTimezoneOffset());
}

export function chargingTime(input: string) {
  const value = latinDigits(input.trim()).replace(" ", "T");
  const match = /^(\d{4}-\d\d-\d\d)T([01]\d|2[0-3]):([0-5]\d)(?::([0-5]\d)(\.\d{1,6})?)?(Z|[+-](?:(?:0\d|1[0-3]):[0-5]\d|14:00))$/.exec(value);
  if (!match || !Number.isFinite(Date.parse(value))) return null;
  const day = new Date(match[1] + "T00:00:00Z");
  if (day.toISOString().slice(0, 10) !== match[1]) return null;
  const iso = match[1] + "T" + match[2] + ":" + match[3] + ":" + (match[4] ?? "00") + (match[5] ?? "") + match[6];
  const micros = BigInt(Date.parse(iso)) * 1000n + BigInt((match[5] ?? ".").slice(1).padEnd(6, "0").slice(3));
  return { iso, micros };
}

export function chargingDraft(event?: ChargingEvent): ChargingDraft {
  return {
    vehicleId: event?.vehicleId ?? "",
    start: event ? originalTime(event.startedOnUtc, event.startOffsetMinutes) : "",
    end: event ? originalTime(event.endedOnUtc, event.endOffsetMinutes) : "",
    energy: event ? String(event.energyKwh) : "",
    cost: event ? String(event.totalCost) : "",
    location: event?.location ?? "",
    reason: "",
  };
}

export function chargingRequest(draft: ChargingDraft, currency: string, transactionId: string, revision?: number) {
  if (!draft.vehicleId) return "vehicle" as const;
  const start = chargingTime(draft.start);
  const end = chargingTime(draft.end);
  if (!start || !end || start.micros >= end.micros) return "period" as const;
  const energyKwh = chargingDecimal(draft.energy);
  const totalCost = chargingDecimal(draft.cost);
  if (!energyKwh || totalCost === null) return "amounts" as const;
  const values = {
    startedOnUtc: start.iso, endedOnUtc: end.iso, energyKwh, totalCost, currency,
    location: draft.location.trim() || null,
  };
  if (revision === undefined) return { ...values, vehicleId: draft.vehicleId, transactionId };
  const reason = draft.reason.trim();
  if (!reason) return "reasonRequired" as const;
  return { ...values, expectedRevision: revision, reason };
}
