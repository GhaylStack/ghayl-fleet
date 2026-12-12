import { parseCsv } from "./csv.ts";

export const columns = ["provider", "transactionId", "vehicleCode", "occurredAt", "amount", "currency", "litres", "odometerKm"] as const;
type Column = typeof columns[number];
type ErrorCode = "size" | "csv" | "headers" | "rows" | "field" | "duplicate";

export type FuelCardRow = {
  provider: string;
  transactionId: string;
  vehicleCode: string;
  occurredAt: string;
  amount: string;
  currency: string;
  litres: string;
  odometerKm: string | null;
};

/** Error metadata deliberately excludes all imported values and source rows. */
export class FuelCardCsvError extends Error {
  readonly code: ErrorCode;
  readonly row?: number;
  readonly field?: Column;
  constructor(code: ErrorCode, row?: number, field?: Column) {
    super("Invalid fuel-card import: " + code);
    this.name = "FuelCardCsvError";
    this.code = code;
    this.row = row;
    this.field = field;
  }
}

// Match the server: count all decimal digits, even across letters or repeated
// separators. This is conservative defense in depth, not general PAN detection.
const looksLikeCard = (value: string) => (value.match(/\p{Nd}/gu)?.length ?? 0) >= 12;

function utcTimestamp(value: string): string | null {
  const parts = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2}):(\d{2})(?:\.\d{1,3})?(Z|[+-]\d{2}:\d{2})$/.exec(value);
  if (!parts) return null;
  const [year, month, day, hour, minute, second] = parts.slice(1, 7).map(Number);
  const calendar = new Date(Date.UTC(year, month - 1, day));
  if (year < 1900 || calendar.getUTCFullYear() !== year || calendar.getUTCMonth() !== month - 1 ||
      calendar.getUTCDate() !== day || hour > 23 || minute > 59 || second > 59) return null;
  const zone = parts[7];
  if (zone !== "Z") {
    const offsetHour = Number(zone.slice(1, 3)), offsetMinute = Number(zone.slice(4, 6));
    if (zone === "-00:00" || offsetHour > 14 || offsetMinute > 59 || (offsetHour === 14 && offsetMinute !== 0)) return null;
  }
  const date = new Date(value);
  if (!Number.isFinite(date.getTime()) || date.getUTCFullYear() < 1900 || date.getUTCFullYear() > 9999) return null;
  return date.toISOString();
}

function decimalField(value: string, row: number, field: Column, maximum: number, positive = false): string {
  if (!/^(?:0|[1-9]\d{0,9})(?:\.\d{1,3})?$/.test(value) || Number(value) > maximum || (positive && Number(value) === 0))
    throw new FuelCardCsvError("field", row, field);
  // Keep decimal text intact: no binary floating-point conversion or rounding
  // of financial values in the import payload. The API must revalidate them.
  return value;
}

// Mapping is local and one-to-one. Reject extra columns even when a user
// could leave them unmapped. Never render cells from an unvalidated file.
function sourceTable(text: string) {
  if (new TextEncoder().encode(text).length > 1024 * 1024) throw new FuelCardCsvError("size");
  let records: string[][];
  try { records = parseCsv(text); }
  catch { throw new FuelCardCsvError("csv"); }
  const [header, ...rows] = records;
  const headers = header?.map(value => value.trim()) ?? [];
  if (headers.length !== columns.length ||
      new Set(headers.map(h => h.toLowerCase())).size !== columns.length ||
      headers.some(h => !/^[\p{L}][\p{L}\p{M}\p{N}() /._-]{0,63}$/u.test(h) || looksLikeCard(h) ||
        /card|\bpan\b|\bpin\b|password|secret|token|بطاق|السر|المرور/i.test(h)))
    throw new FuelCardCsvError("headers");
  if (!rows.length || rows.length > 500) throw new FuelCardCsvError("rows");
  return { headers, rows };
}

export function fuelCardHeaders(text: string) {
  return sourceTable(text).headers;
}

/** Canonical CSV preview only; does not authorize, reconcile, store or write. */
export function parseFuelCardCsv(text: string, mapping?: readonly string[]): FuelCardRow[] {
  const { headers, rows } = sourceTable(text);
  const sources = mapping ?? columns;
  if (sources.length !== columns.length || new Set(sources).size !== columns.length ||
      sources.some(name => !headers.includes(name))) throw new FuelCardCsvError("headers");
  const seen = new Set<string>();
  return rows.map((cells, index) => {
    const row = index + 1;
    if (cells.length !== columns.length) throw new FuelCardCsvError("rows", row);
    const read = (field: Column) => {
      const value = cells[headers.indexOf(sources[columns.indexOf(field)])];
      if (value.trim() !== value) throw new FuelCardCsvError("field", row, field);
      return value;
    };
    const rawProvider = read("provider");
    if (!/^[A-Za-z0-9][A-Za-z0-9-]{0,49}$/.test(rawProvider) || looksLikeCard(rawProvider)) throw new FuelCardCsvError("field", row, "provider");
    const provider = rawProvider.toLowerCase();
    const transactionId = read("transactionId");
    if (!/^[A-Za-z0-9][A-Za-z0-9._-]{0,99}$/.test(transactionId) || looksLikeCard(transactionId)) throw new FuelCardCsvError("field", row, "transactionId");
    const vehicleCode = read("vehicleCode");
    if (/[\uD800-\uDFFF]/.test(vehicleCode) || !/^[\p{L}\p{N}][\p{L}\p{N}._-]{0,49}$/u.test(vehicleCode) || looksLikeCard(vehicleCode)) throw new FuelCardCsvError("field", row, "vehicleCode");
    const occurredAt = utcTimestamp(read("occurredAt"));
    if (occurredAt === null) throw new FuelCardCsvError("field", row, "occurredAt");
    const currency = read("currency");
    if (!/^[A-Z]{3}$/.test(currency)) throw new FuelCardCsvError("field", row, "currency");
    const amount = decimalField(read("amount"), row, "amount", 1_000_000_000);
    const litres = decimalField(read("litres"), row, "litres", 100_000, true);
    const odometer = read("odometerKm");
    const odometerKm = odometer === "" ? null : decimalField(odometer, row, "odometerKm", 100_000_000);
    const key = JSON.stringify([provider, transactionId]);
    if (seen.has(key)) throw new FuelCardCsvError("duplicate", row, "transactionId");
    seen.add(key);
    return { provider, transactionId, vehicleCode, occurredAt, amount, currency, litres, odometerKm };
  });
}
