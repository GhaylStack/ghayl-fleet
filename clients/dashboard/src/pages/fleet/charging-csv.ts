import { chargingRequest } from "./charging-model.ts";
import { parseCsv } from "./csv.ts";

const columns = ["transactionId", "start", "end", "energyKwh", "totalCost", "location"] as const;
export const chargingCsvTemplate = columns.join(",") + "\r\n";
export const chargingCsvMaxBytes = 128 * 1024;

export function chargingCsvRows(text: string, vehicleId: string, currency: string) {
  if (new TextEncoder().encode(text).length > chargingCsvMaxBytes) throw new Error("Invalid charging CSV size");
  const [header, ...rows] = parseCsv(text);
  const names = header?.map(name => name.trim()) ?? [];
  if (!vehicleId || !rows.length || rows.length > 100 || names.length !== columns.length ||
      new Set(names).size !== columns.length || columns.some(name => !names.includes(name)))
    throw new Error("Invalid charging CSV columns or rows");

  const positions = columns.map(name => names.indexOf(name));
  const seen = new Set<string>();
  const result = rows.map(row => {
    const [sourceId, start, end, energy, cost, location] = positions.map(index => row[index]);
    if (row.length !== columns.length) throw new Error("Invalid charging CSV row length");
    const transactionId = sourceId.trim().toLowerCase();
    if (!/^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/.test(transactionId) ||
        transactionId === "00000000-0000-0000-0000-000000000000" || seen.has(transactionId) ||
        location.trim().length > 200 || location.includes("\0"))
      throw new Error("Invalid charging CSV transaction or location");
    seen.add(transactionId);
    const request = chargingRequest({ vehicleId, start, end, energy, cost, location, reason: "" }, currency, transactionId);
    if (typeof request === "string" || !("vehicleId" in request)) throw new Error("Invalid charging CSV values");
    return request;
  });
  if (new TextEncoder().encode(JSON.stringify({ rows: result })).length > chargingCsvMaxBytes)
    throw new Error("Invalid charging request size");
  return result;
}
