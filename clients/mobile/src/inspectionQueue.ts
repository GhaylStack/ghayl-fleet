import type { SQLiteDatabase } from "expo-sqlite";
export type Grant = {
  vehicleId: string;
  expectedVehicleRevision: number;
  captureGrant: string;
};
export type Item = {
  label: string;
  result: "" | "pass" | "fail" | "not-applicable";
  notes: string;
};
export type Draft = Grant & {
  operationId: string;
  vehicle: string;
  meter: string;
  items: Item[];
};
export type State = "draft" | "pending" | "conflict" | "denied" | "invalid";
export type Entry = {
  id: string;
  state: State;
  draft: string;
  payload: string | null;
};
export const blank = (): Item => ({ label: "", result: "", notes: "" });
export function submission(d: Draft) {
  const meter = d.meter.trim();
  if (
    !/^\d{1,9}(\.\d{1,3})?$/.test(meter) ||
    Number(meter) > 100000000 ||
    !d.captureGrant ||
    !Number.isSafeInteger(d.expectedVehicleRevision) ||
    d.expectedVehicleRevision < 1 ||
    !d.items.length ||
    d.items.length > 100 ||
    d.items.every((i) => i.result === "not-applicable") ||
    d.items.some(
      (i) =>
        !i.label.trim() ||
        i.label.length > 200 ||
        !["pass", "fail", "not-applicable"].includes(i.result) ||
        i.notes.length > 2000 ||
        (i.result === "fail" && !i.notes.trim()),
    )
  )
    return null;
  return JSON.stringify({
    operationId: d.operationId,
    expectedVehicleRevision: d.expectedVehicleRevision,
    captureGrant: d.captureGrant,
    inspection: {
      vehicleId: d.vehicleId,
      odometerKm: Number(meter),
      items: d.items,
      blocksOperation: true,
      createWorkOrder: true,
    },
  });
}
export function rejection(status?: number): Exclude<State, "draft"> {
  if (status === 409) return "conflict";
  if (status === 403 || status === 404) return "denied";
  if (status === 400 || status === 422) return "invalid";
  return "pending";
}
export function acknowledged(reply: unknown, vehicleId: string) {
  if (!reply || typeof reply !== "object") return false;
  const r = reply as { id?: unknown; vehicleId?: unknown };
  return (
    typeof r.id === "string" &&
    /^[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}$/i.test(r.id) &&
    r.vehicleId === vehicleId
  );
}
export async function requireCipher(
  read: () => Promise<{ cipher_version?: string } | null>,
) {
  const row = await read();
  if (!row?.cipher_version?.trim())
    throw Error("Encrypted storage unavailable");
}
export function encryptedHeader(header: string) {
  const value = header.trim();
  return (
    /^[A-Za-z0-9+/]{22}==$/.test(value) && value !== "U1FMaXRlIGZvcm1hdCAzAA=="
  );
}
export function mayOpen(
  exists: boolean,
  hasKey: boolean,
  onlineActor?: string,
) {
  return exists === hasKey && (exists || !!onlineActor);
}
export function sameScope(
  saved: { origin: string; tenant: string; session: string; actor: string },
  current: {
    origin: string;
    tenant: string;
    session: string;
    actor?: string;
    expires: string;
  },
) {
  return (
    !!saved.actor &&
    !!saved.session &&
    saved.session === current.session &&
    saved.origin === current.origin &&
    saved.tenant === current.tenant &&
    (current.actor === undefined || saved.actor === current.actor) &&
    Date.parse(current.expires) > Date.now()
  );
}

export function canInspect(rights: readonly string[]) {
  return (
    rights.includes("Permissions.Fleet.View") &&
    rights.includes("Permissions.Fleet.Maintain")
  );
}

export const schema =
  "CREATE TABLE queue(id TEXT PRIMARY KEY,state TEXT NOT NULL,draft TEXT NOT NULL,payload TEXT)";
export function operations(
  withDatabase: <T>(fn: (db: SQLiteDatabase) => Promise<T>) => Promise<T>,
) {
  return {
    list: () =>
      withDatabase((db) =>
        db.getAllAsync<Entry>("SELECT * FROM queue ORDER BY rowid DESC"),
      ),
    save: (d: Draft) =>
      withDatabase(async (db) => {
        const r = await db.runAsync(
          "INSERT INTO queue(id,state,draft) VALUES(?,'draft',?) ON CONFLICT(id) DO UPDATE SET draft=excluded.draft WHERE queue.payload IS NULL",
          d.operationId,
          JSON.stringify(d),
        );
        if (r.changes !== 1) throw Error("Frozen");
      }),
    // Commit the exact request before transport. A crash, timeout or cancellation
    // leaves these bytes available even if the server already committed.
    freeze: (id: string) =>
      withDatabase(async (db) => {
        const row = await db.getFirstAsync<Entry>(
          "SELECT * FROM queue WHERE id=?",
          id,
        );
        if (!row) throw Error("Missing");
        const draft: Draft = JSON.parse(row.draft);
        const body = row.payload ?? submission(draft);
        if (!body || id !== draft.operationId) throw Error("Incomplete");
        await db.runAsync(
          "UPDATE queue SET state='pending',payload=? WHERE id=?",
          body,
          id,
        );
        return { body, vehicleId: draft.vehicleId };
      }),
    mark: (id: string, state: Exclude<State, "draft">) =>
      withDatabase((db) =>
        db.runAsync(
          "UPDATE queue SET state=? WHERE id=? AND payload IS NOT NULL",
          state,
          id,
        ),
      ),
    // A vehicle can have more than one draft. Remove them atomically when
    // the server denies this vehicle, including drafts awaiting a retry.
    revoke: (vehicleId: string) =>
      withDatabase((db) =>
        db.runAsync(
          "DELETE FROM queue WHERE json_extract(draft, '$.vehicleId')=?",
          vehicleId,
        ),
      ),
    remove: (id: string) =>
      withDatabase((db) => db.runAsync("DELETE FROM queue WHERE id=?", id)),
  };
}
