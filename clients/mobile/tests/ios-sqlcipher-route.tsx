import { useEffect, useState } from "react";
import { AppState, Text, View } from "react-native";
import { useLocalSearchParams } from "expo-router";
import {
  CryptoDigestAlgorithm,
  digestStringAsync,
  getRandomBytesAsync,
} from "expo-crypto";
import * as FS from "expo-file-system/legacy";
import * as Secure from "expo-secure-store";
import { openDatabaseAsync } from "expo-sqlite";
import {
  encryptedHeader,
  operations,
  requireCipher,
  schema,
  type Draft,
} from "../src/inspectionQueue";

// The local smoke runner copies this module into its disposable Expo Router tree.
const database = "queue.db";
const keyName = "ghayl.simulator.smoke.key.v1";
const secureOptions = {
  keychainAccessible: Secure.WHEN_UNLOCKED_THIS_DEVICE_ONLY,
  keychainService: "ghayl.simulator.smoke.v1",
};
const label = "Ghayl synthetic simulator smoke";
const draft: Draft = {
  operationId: "7fa28a6b-1771-4b9d-9ba7-a290d337165a",
  vehicleId: "8e046d54-5dfc-4ad6-adbd-9d081466a5a2",
  vehicle: label,
  expectedVehicleRevision: 1,
  captureGrant: "synthetic-no-server-capture-grant",
  meter: "12",
  items: [{ label: "Synthetic tire check", result: "pass", notes: label }],
};

type Phase = "write" | "reopen";

function directory() {
  if (!FS.documentDirectory) throw Error("Fixture directory unavailable");
  return FS.documentDirectory + "ghayl-simulator-smoke/";
}

function assert(value: unknown) {
  if (!value) throw Error("Synthetic fixture assertion failed");
}

async function report(name: string, value: object) {
  const folder = directory();
  await FS.makeDirectoryAsync(folder, { intermediates: true });
  await FS.writeAsStringAsync(folder + name + ".json", JSON.stringify(value));
}

async function open(folder: string, key?: string) {
  const db = await openDatabaseAsync(
    database,
    { useNewConnection: true },
    folder,
  );
  try {
    if (key !== undefined) {
      assert(/^[a-f0-9]{64}$/.test(key));
      await db.execAsync(`PRAGMA key = "x'${key}'"`);
    }
    await requireCipher(() => db.getFirstAsync("PRAGMA cipher_version"));
    return db;
  } catch (error) {
    await db.closeAsync();
    throw error;
  }
}

async function rejectsRead(folder: string, key?: string) {
  const db = await open(folder, key);
  try {
    try {
      await db.getFirstAsync("SELECT id FROM queue LIMIT 1");
      return false;
    } catch {
      return true;
    }
  } finally {
    await db.closeAsync();
  }
}

async function run(phase: Phase) {
  let step = "directory";
  try {
    const folder = directory();
    await FS.makeDirectoryAsync(folder, { intermediates: true });
    step = "key";
    let key = await Secure.getItemAsync(keyName, secureOptions);
    const exists = (await FS.getInfoAsync(folder + database)).exists;
    if (phase === "write") {
      assert(!key && !exists);
      const random = await getRandomBytesAsync(32);
      key = Array.from(random, (byte) =>
        byte.toString(16).padStart(2, "0"),
      ).join("");
      await Secure.setItemAsync(keyName, key, secureOptions);
    } else {
      assert(exists && key);
    }
    if (!key) throw Error("Fixture key unavailable");

    step = "provider";
    const db = await open(folder, key);
    let cipherVersion: string | undefined;
    let cipherProvider: string | undefined;
    let providerVersion: string | undefined;
    let payloadSha256: string;
    try {
      cipherVersion = (
        await db.getFirstAsync<{ cipher_version: string }>(
          "PRAGMA cipher_version",
        )
      )?.cipher_version;
      cipherProvider = (
        await db.getFirstAsync<{ cipher_provider: string }>(
          "PRAGMA cipher_provider",
        )
      )?.cipher_provider;
      providerVersion = (
        await db.getFirstAsync<{ cipher_provider_version: string }>(
          "PRAGMA cipher_provider_version",
        )
      )?.cipher_provider_version;
      assert(/^4\.17\.0(?:\s|$)/.test(cipherVersion ?? ""));
      assert(
        cipherProvider?.replaceAll(" ", "").toLowerCase() === "commoncrypto",
      );
      assert(providerVersion?.trim());
      step = "queue";
      const queue = operations((operation) => operation(db));
      if (phase === "write") {
        await db.execAsync(
          "PRAGMA temp_store=MEMORY; PRAGMA secure_delete=ON; PRAGMA journal_mode=DELETE; PRAGMA synchronous=FULL",
        );
        await db.execAsync(schema);
        await queue.save(draft);
        await queue.freeze(draft.operationId);
      }
      const rows = await queue.list();
      assert(
        rows.length === 1 &&
          rows[0].id === draft.operationId &&
          rows[0].state === "pending",
      );
      const payload = rows[0].payload;
      if (!payload?.includes(label))
        throw Error("Fixture outbox payload unavailable");
      payloadSha256 = await digestStringAsync(
        CryptoDigestAlgorithm.SHA256,
        payload,
      );
    } finally {
      await db.closeAsync();
    }

    step = "encrypted-header";
    const header = await FS.readAsStringAsync(folder + database, {
      encoding: FS.EncodingType.Base64,
      position: 0,
      length: 16,
    });
    assert(encryptedHeader(header));
    if (phase === "reopen") {
      step = "incorrect-key";
      const wrongKey = `${key[0] === "0" ? "1" : "0"}${key.slice(1)}`;
      assert(await rejectsRead(folder, wrongKey));
      assert(await rejectsRead(folder));
      await Secure.deleteItemAsync(keyName, secureOptions);
    }

    await report(phase, {
      status: "pass",
      phase,
      cipherVersion,
      cipherProvider,
      providerVersion,
      payloadSha256,
    });
    return "PASS";
  } catch {
    await report(phase, { status: "fail", phase, step });
    return `FAIL (${step})`;
  }
}

export default function SimulatorSqlCipherProbe() {
  const { phase } = useLocalSearchParams<{ phase?: string }>();
  const [result, setResult] = useState("Waiting");
  useEffect(() => {
    if (phase !== "write" && phase !== "reopen") return;
    void run(phase).then(setResult, () => setResult("FAIL (report)"));
  }, [phase]);
  useEffect(() => {
    if (result !== "PASS" || phase !== "reopen") return;
    let sawBackground = false;
    const listener = AppState.addEventListener("change", (state) => {
      if (state === "background") sawBackground = true;
      if (state === "active" && sawBackground) {
        void report("lifecycle", {
          status: "pass",
          observed: ["background", "active"],
        }).catch(() => {});
      }
    });
    void report("lifecycle-ready", { status: "pass" }).catch(() => {});
    return () => listener.remove();
  }, [phase, result]);
  return (
    <View
      style={{
        flex: 1,
        justifyContent: "center",
        alignItems: "center",
        backgroundColor: "white",
      }}
    >
      <Text accessibilityRole="header" style={{ color: "black" }}>
        {label}
      </Text>
      <Text style={{ color: "black" }}>
        {phase}: {result}
      </Text>
    </View>
  );
}
