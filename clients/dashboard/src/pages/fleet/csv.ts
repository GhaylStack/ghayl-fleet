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
