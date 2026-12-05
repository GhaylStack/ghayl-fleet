import { expect, test } from "@playwright/test";
import { readFileSync } from "node:fs";
import path from "node:path";
import {
  csvCell,
  parseCsv,
  parseVehicleImport,
} from "../../src/pages/fleet/csv";
import {
  fromCanonical,
  toCanonical,
  toLocalInput,
  localInputToIso,
} from "../../src/pages/fleet/units";

test("regional conversion preserves real instants and canonical measurements", () => {
  expect(localInputToIso("2026-12-05T08:30", "Asia/Muscat")).toBe(
    "2026-12-05T04:30:00.000Z",
  );
  expect(toLocalInput("2026-12-04T23:45:00Z", "Asia/Muscat")).toBe(
    "2026-12-05T03:45",
  );
  expect(localInputToIso("2026-07-01T09:00", "America/New_York")).toBe(
    "2026-07-01T13:00:00.000Z",
  );
  expect(localInputToIso("2026-12-01T09:00", "America/New_York")).toBe(
    "2026-12-01T14:00:00.000Z",
  );
  expect(() =>
    localInputToIso("2026-03-08T02:30", "America/New_York"),
  ).toThrow();
  expect(
    toCanonical(10, "litres", { distanceUnit: "mi", volumeUnit: "gallon" }),
  ).toBeCloseTo(37.85411784, 8);
  expect(
    fromCanonical(1609.344, "odometerKm", {
      distanceUnit: "mi",
      volumeUnit: "gallon",
    }),
  ).toBeCloseTo(1000, 8);
});
test("CSV import accepts quoted Unicode and newlines while rejecting ambiguous headers and malformed rows", () => {
  expect(parseCsv('\uFEFFa,b\r\n"مسقط، عمان","line 1\nline 2"\r\n')).toEqual([
    ["a", "b"],
    ["مسقط، عمان", "line 1\nline 2"],
  ]);
  const rows = parseVehicleImport(
    'code,registration,make,model,year\r\nC01,AB123,"Maker, Inc.","Model ""A""",2026\r\n',
  );
  expect(rows[0]).toMatchObject({
    code: "C01",
    make: "Maker, Inc.",
    model: 'Model "A"',
    year: 2026,
    odometerKm: 0,
  });
  expect(() =>
    parseVehicleImport("code,code,make,model,year\nC01,AB,Toyota,X,2026"),
  ).toThrow();
  expect(() =>
    parseVehicleImport(
      "code,registration,make,model,year\nC01,AB,Toyota,X,not-a-number",
    ),
  ).toThrow();
  expect(() => parseCsv('a,b\n"unclosed,b')).toThrow();
  expect(() => parseCsv('a,b\n"closed"unexpected,b')).toThrow();
});
test("CSV exports neutralize spreadsheet formulas without changing ordinary text", () => {
  expect(csvCell('=HYPERLINK("https://example.test")')).toBe(
    '"\'=HYPERLINK(""https://example.test"")"',
  );
  expect(csvCell("  +SUM(1,2)")).toBe('"\'  +SUM(1,2)"');
  expect(csvCell("@user")).toBe('"\'@user"');
  expect(csvCell("CAR-01")).toBe('"CAR-01"');
});
test("every Fleet user-facing key is available in Arabic and English with matching variables", () => {
  const read = (locale: string) =>
    JSON.parse(
      readFileSync(
        path.join(process.cwd(), "src/locales", locale, "fleet.json"),
        "utf8",
      ),
    ) as Record<string, string>;
  const en = read("en-US");
  const ar = read("ar-OM");
  expect(Object.keys(ar).sort()).toEqual(Object.keys(en).sort());
  for (const key of Object.keys(en)) {
    expect(ar[key].trim(), key).not.toBe("");
    const vars = (value: string) =>
      [...value.matchAll(/{{(.*?)}}/g)].map((match) => match[1]).sort();
    expect(vars(ar[key]), key).toEqual(vars(en[key]));
  }
});
