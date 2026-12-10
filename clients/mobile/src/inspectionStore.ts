import { Platform } from "react-native";
import * as Secure from "expo-secure-store";
import * as FS from "expo-file-system/legacy";
import { getRandomBytesAsync } from "expo-crypto";
import type { SQLiteDatabase } from "expo-sqlite";
import type { Stored } from "./session";
import {
  encryptedHeader,
  mayOpen,
  requireCipher,
  sameScope,
  operations,
  schema,
} from "./inspectionQueue";

export const sessionKey = "mobile.session.v1";
export type LocalSession = Stored & { session?: string };
const key = "mobile.inspection.key.v1";
const options = {
  requireAuthentication: true,
  keychainAccessible: Secure.WHEN_UNLOCKED_THIS_DEVICE_ONLY,
  keychainService: "mobile.inspections.v1",
};
const folder = FS.documentDirectory + "inspection-private/";
const filename = "queue.db";
let tail = Promise.resolve();
function serial<T>(f: () => Promise<T>) {
  const next = tail.then(f);
  tail = next.then(
    () => {},
    () => {},
  );
  return next;
}
let current: { db: SQLiteDatabase; lease: symbol; expires: number } | undefined;
async function close() {
  const old = current;
  current = undefined;
  await old?.db.closeAsync();
}
export function purgeInspections() {
  return serial(async () => {
    await close();
    try {
      await Secure.deleteItemAsync(key, options);
    } finally {
      if (FS.documentDirectory)
        await FS.deleteAsync(folder, { idempotent: true });
    }
  });
}
async function check(db: SQLiteDatabase) {
  await requireCipher(() =>
    db.getFirstAsync<{ cipher_version: string }>("PRAGMA cipher_version"),
  );
}
export async function cipherAvailable() {
  try {
    if (
      !["android", "ios"].includes(Platform.OS) ||
      !FS.documentDirectory ||
      !Secure.canUseBiometricAuthentication()
    )
      return false;
    const sql = await import("expo-sqlite");
    const db = await sql.openDatabaseAsync(":memory:", {
      useNewConnection: true,
    });
    try {
      await check(db);
      return true;
    } finally {
      await db.closeAsync();
    }
  } catch {
    return false;
  }
}
export async function hasLocalInspections() {
  return (
    !!FS.documentDirectory && (await FS.getInfoAsync(folder + filename)).exists
  );
}
export function unlock(
  origin: string,
  actor: string | undefined,
  signal: AbortSignal,
  prompt: string,
) {
  return serial(async () => {
    signal.throwIfAborted();
    await close();
    if (!(await cipherAvailable())) throw Error("Unavailable");
    const raw = await Secure.getItemAsync(sessionKey);
    const stored: LocalSession = raw ? JSON.parse(raw) : {};
    const scope = {
      origin: stored.origin,
      tenant: stored.tenant,
      session: stored.session || "",
      actor,
      expires: stored.refreshTokenExpiresAt,
    };
    if (
      origin !== scope.origin ||
      !scope.tenant ||
      !scope.session ||
      !(Date.parse(scope.expires) > Date.now())
    )
      throw Error("Session unavailable");
    const exists = await hasLocalInspections();
    const auth = { ...options, authenticationPrompt: prompt };
    const prior = await Secure.getItemAsync(key, auth);
    // Never recreate a lost database under a surviving iOS Keychain item, or replace
    // an inaccessible key for existing data. Recovery requires explicit erasure.
    if (!mayOpen(exists, !!prior, actor)) throw Error("Unlock failed");
    let secret: {
      origin: string;
      tenant: string;
      session: string;
      actor: string;
      hex: string;
    };
    if (prior) secret = JSON.parse(prior);
    else {
      const bytes = await getRandomBytesAsync(32);
      secret = {
        origin,
        tenant: scope.tenant,
        session: scope.session,
        actor: actor!,
        hex: Array.from(bytes, (b) => b.toString(16).padStart(2, "0")).join(""),
      };
      await Secure.setItemAsync(key, JSON.stringify(secret), auth);
    }
    if (!sameScope(secret, scope) || !/^[a-f0-9]{64}$/.test(secret.hex))
      throw Error("Unlock failed");
    signal.throwIfAborted();
    const sql = await import("expo-sqlite");
    await FS.makeDirectoryAsync(folder, { intermediates: true });
    const db = await sql.openDatabaseAsync(
      filename,
      { useNewConnection: true },
      folder,
    );
    const lease = Symbol();
    try {
      // SQLCipher's key PRAGMA cannot bind parameters. Only validated random hex enters this statement.
      await db.execAsync(`PRAGMA key = "x'${secret.hex}'"`);
      await check(db);
      await db.execAsync(
        "PRAGMA temp_store=MEMORY; PRAGMA secure_delete=ON; PRAGMA journal_mode=DELETE; PRAGMA synchronous=FULL",
      );
      if (!exists) await db.execAsync(schema);
      await db.getFirstAsync("SELECT id FROM queue LIMIT 1");
      // Only the empty schema may exist until the on-disk header is checked.
      const header = await FS.readAsStringAsync(folder + filename, {
        encoding: FS.EncodingType.Base64,
        position: 0,
        length: 16,
      });
      if (!encryptedHeader(header))
        throw Error("Unencrypted or missing header");
      signal.throwIfAborted();
      current = { db, lease, expires: Date.parse(scope.expires) };
    } catch {
      await db.closeAsync();
      throw Error("Unlock failed");
    }
    const withDatabase = <T>(fn: (db: SQLiteDatabase) => Promise<T>) =>
      serial(async () => {
        signal.throwIfAborted();
        if (current?.lease !== lease || Date.now() >= current.expires)
          throw Error("Locked");
        const value = await fn(current.db);
        signal.throwIfAborted();
        return value;
      });
    return {
      expires: Date.parse(scope.expires),
      lock: () =>
        serial(async () => {
          if (current?.lease === lease) await close();
        }),
      signal,
      ...operations(withDatabase),
    };
  });
}
export type Box = Awaited<ReturnType<typeof unlock>>;
