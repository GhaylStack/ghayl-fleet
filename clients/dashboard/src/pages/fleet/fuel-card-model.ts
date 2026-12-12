import { parseFuelCardCsv } from "./fuel-card-csv.ts";
export const maxBytes = 1024 * 1024;
export function prepare(bytes: ArrayBuffer, mapping?: readonly string[]) {
  if (bytes.byteLength > maxBytes) throw Error();
  const rows = parseFuelCardCsv(
    new TextDecoder("utf-8", { fatal: true }).decode(bytes), mapping,
  );
  const body = JSON.stringify(rows);
  if (new TextEncoder().encode(body).length > maxBytes) throw Error();
  return {
    body,
    preview: rows.map(
      ({ vehicleCode, occurredAt, amount, currency, litres, odometerKm }) => ({
        vehicleCode,
        occurredAt,
        amount,
        currency,
        litres,
        odometerKm,
      }),
    ),
  };
}
export function checkedCount(
  value: unknown,
  key: "validated" | "imported",
  count: number,
) {
  if (
    !value ||
    typeof value !== "object" ||
    Object.keys(value).length !== 1 ||
    Reflect.get(value, key) !== count
  )
    throw Error();
  return count;
}
