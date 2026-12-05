/** RFC 4180-style parser: quoted commas/newlines, escaped quotes and a UTF-8 BOM. */
export function parseCsv(text: string): string[][] {
  const rows: string[][] = [];
  let row: string[] = [];
  let field = "";
  let quoted = false;
  let closedQuote = false;
  const source = text.replace(/^\uFEFF/, "");
  for (let i = 0; i < source.length; i++) {
    const char = source[i];
    if (quoted) {
      if (char === '"') {
        if (source[i + 1] === '"') {
          field += '"';
          i++;
        } else {
          quoted = false;
          closedQuote = true;
        }
      } else field += char;
      continue;
    }
    if (char === '"') {
      if (field || closedQuote) throw new Error("Invalid quote");
      quoted = true;
      continue;
    }
    if (char === ",") {
      row.push(field);
      field = "";
      closedQuote = false;
      continue;
    }
    if (char === "\n" || char === "\r") {
      if (char === "\r" && source[i + 1] === "\n") i++;
      row.push(field);
      if (row.some((value) => value !== "")) rows.push(row);
      row = [];
      field = "";
      closedQuote = false;
      continue;
    }
    if (closedQuote) throw new Error("Unexpected text after quote");
    field += char;
  }
  if (quoted) throw new Error("Unclosed quote");
  row.push(field);
  if (row.some((value) => value !== "")) rows.push(row);
  return rows;
}
const requiredHeaders = ["code", "registration", "make", "model", "year"];
const acceptedHeaders = [
  ...requiredHeaders,
  "kind",
  "fuelType",
  "odometerKm",
  "engineHours",
  "technicalStatus",
  "ownership",
  "registrationExpiry",
  "insuranceExpiry",
  "seats",
  "notes",
];
export function parseVehicleImport(text: string): Record<string, unknown>[] {
  const [header, ...rows] = parseCsv(text);
  if (!header || rows.length === 0 || rows.length > 500)
    throw new Error("Invalid rows");
  const columns = header.map((value) => value.trim());
  if (
    new Set(columns).size !== columns.length ||
    requiredHeaders.some((key) => !columns.includes(key)) ||
    columns.some((key) => !acceptedHeaders.includes(key))
  )
    throw new Error("Invalid headers");
  return rows.map((row) => {
    if (row.length !== columns.length) throw new Error("Invalid row length");
    const record: Record<string, unknown> = {
      kind: "car",
      fuelType: "petrol",
      odometerKm: 0,
      engineHours: 0,
      technicalStatus: "ready",
      ownership: "owned",
      seats: 5,
    };
    columns.forEach((key, i) => {
      const value = row[i].trim();
      if (["year", "odometerKm", "engineHours", "seats"].includes(key)) {
        const numeric = Number(value);
        if (!value || !Number.isFinite(numeric))
          throw new Error("Invalid numeric value");
        record[key] = numeric;
      } else record[key] = value || null;
    });
    return record;
  });
}
export function downloadFile(blob: Blob, filename: string) {
  const url = URL.createObjectURL(blob);
  const anchor = document.createElement("a");
  anchor.href = url;
  anchor.download = filename;
  document.body.appendChild(anchor);
  anchor.click();
  anchor.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
export function csvCell(value: unknown) {
  let text = String(value ?? "");
  if (/^[\s]*[=+\-@\t\r]/.test(text)) text = `'${text}`;
  return `"${text.replaceAll('"', '""')}"`;
}
export const vehicleCsvTemplate =
  "code,registration,make,model,year,kind,fuelType,odometerKm,technicalStatus,ownership,seats\r\n";

export type VehicleCsvSheet = { headers: string[]; rows: string[][] };
export type VehicleColumnMapping = Record<string, number>;
export const vehicleImportFields = acceptedHeaders;
export const requiredVehicleImportFields = requiredHeaders;
export class VehicleMappingError extends Error {
  readonly row?: number;
  readonly field?: string;
  constructor(row?: number, field?: string) {
    super("Invalid vehicle column mapping or value");
    this.row = row;
    this.field = field;
  }
}
export function readVehicleCsv(text: string): VehicleCsvSheet {
  const [header, ...rows] = parseCsv(text);
  if (!header || !rows.length || rows.length > 500) throw new VehicleMappingError();
  const headers = header.map(value => value.trim());
  if (headers.some(value => !value) || new Set(headers).size !== headers.length || rows.some(row => row.length !== headers.length))
    throw new VehicleMappingError();
  return { headers, rows };
}
const normalizeColumn = (value: string) => value.toLocaleLowerCase().replace(/[\s_-]+/g, "");
export function inferVehicleMapping(headers: string[]): VehicleColumnMapping {
  const aliases: Record<string, string[]> = {
    code: ["vehicle code", "asset id", "asset code", "رمز المركبة"],
    registration: ["plate", "license plate", "registration number", "رقم اللوحة", "اللوحة"],
    make: ["manufacturer", "brand", "الماركة"], model: ["series", "الطراز"],
    year: ["model year", "سنة الصنع"], odometerKm: ["odometer km", "العداد بالكيلومتر"],
  };
  return Object.fromEntries(acceptedHeaders.flatMap(field => {
    const candidates = [field, ...(aliases[field] ?? [])].map(normalizeColumn);
    const index = headers.findIndex(header => candidates.includes(normalizeColumn(header)));
    return index < 0 ? [] : [[field, index]];
  }));
}
export function validVehicleMapping(headers: string[], mapping: VehicleColumnMapping) {
  const indices = acceptedHeaders.filter(key => mapping[key] !== undefined).map(key => mapping[key]);
  return requiredHeaders.every(key => Number.isInteger(mapping[key])) &&
    indices.every(index => Number.isInteger(index) && index >= 0 && index < headers.length) && new Set(indices).size === indices.length;
}
export function mapVehicleCsv(sheet: VehicleCsvSheet, mapping: VehicleColumnMapping): Record<string, unknown>[] {
  if (!validVehicleMapping(sheet.headers, mapping)) throw new VehicleMappingError();
  return sheet.rows.map((row, index) => {
    const record: Record<string, unknown> = { kind: "car", fuelType: "petrol", odometerKm: 0, engineHours: 0,
      technicalStatus: "ready", ownership: "owned", seats: 5 };
    for (const field of acceptedHeaders) {
      const source = mapping[field];
      if (source === undefined) continue;
      const value = row[source].trim();
      if (!value && ["kind", "fuelType", "technicalStatus", "ownership"].includes(field)) continue;
      if (["year", "odometerKm", "engineHours", "seats"].includes(field)) {
        if (!value && !requiredHeaders.includes(field)) continue;
        if (!value || !/^[+-]?(?:\d+(?:\.\d*)?|\.\d+)$/.test(value) || !Number.isFinite(Number(value)))
          throw new VehicleMappingError(index + 1, field);
        record[field] = Number(value);
      } else record[field] = value || null;
    }
    return record;
  });
}
export function restoreVehicleMapping(value: unknown, headers: string[]): VehicleColumnMapping | null {
  if (!value || typeof value !== "object" || !("headers" in value) || !("mapping" in value)) return null;
  const stored = value as { headers: unknown; mapping: unknown };
  if (!Array.isArray(stored.headers) || JSON.stringify(stored.headers) !== JSON.stringify(headers) ||
    !stored.mapping || typeof stored.mapping !== "object") return null;
  const mapping = Object.fromEntries(acceptedHeaders.flatMap(field => {
    const index = (stored.mapping as Record<string, unknown>)[field];
    return typeof index === "number" ? [[field, index]] : [];
  }));
  return validVehicleMapping(headers, mapping) ? mapping : null;
}
