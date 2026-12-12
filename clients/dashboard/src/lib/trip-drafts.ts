/** Explicit, tab-local odometer drafts. No tokens, locations, notes or passenger details. */
const prefix = "ghayl.fleet.reading.v1:";
export const readingKey = (tenant: string, subject: string, trip: string, action: string) =>
  prefix + [tenant, subject, trip, action].map(encodeURIComponent).join(":");

export type ReadingDraft = {
  revision: number;
  vehicle: string;
  unit: string;
  value: number;
  saved: number;
};

export function readDraft(key: string): ReadingDraft | "invalid" | "blocked" | null {
  try {
    const raw = sessionStorage.getItem(key);
    if (raw === null) return null;
    const data = JSON.parse(raw);
    if (!data || !Number.isSafeInteger(data.revision) || data.revision < 1 ||
        typeof data.vehicle !== "string" || !data.vehicle || !["km", "mi"].includes(data.unit) ||
        !Number.isFinite(data.value) || data.value < 0 || !Number.isSafeInteger(data.saved) ||
        data.saved > Date.now() || Date.now() - data.saved > 86_400_000) return "invalid";
    return data;
  } catch (error) {
    return error instanceof SyntaxError ? "invalid" : "blocked";
  }
}

export function writeDraft(key: string, draft: ReadingDraft | null) {
  try {
    if (draft) sessionStorage.setItem(key, JSON.stringify(draft));
    else sessionStorage.removeItem(key);
    return true;
  } catch { return false; }
}

export function clearTripDrafts() {
  try {
    for (let index = sessionStorage.length - 1; index >= 0; index--) {
      const key = sessionStorage.key(index);
      if (key?.startsWith(prefix)) sessionStorage.removeItem(key);
    }
  } catch { /* Storage restrictions must never block sign-out. */ }
}
