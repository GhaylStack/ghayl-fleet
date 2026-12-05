export type MeasurementSettings = { distanceUnit: string; volumeUnit: string };
export function fromCanonical(
  value: number,
  name: string,
  settings: MeasurementSettings,
) {
  if (name.endsWith("Km") && settings.distanceUnit === "mi")
    return value / 1.609344;
  if (
    (name === "litres" || name === "fuelLitres") &&
    settings.volumeUnit === "gallon"
  )
    return value / 3.785411784;
  return value;
}
export function toCanonical(
  value: number,
  name: string,
  settings: MeasurementSettings,
) {
  if (name.endsWith("Km") && settings.distanceUnit === "mi")
    return value * 1.609344;
  if (
    (name === "litres" || name === "fuelLitres") &&
    settings.volumeUnit === "gallon"
  )
    return value * 3.785411784;
  return value;
}
export function toLocalInput(value: string, timeZone: string): string {
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return "";
  const parts = new Intl.DateTimeFormat("en-CA", {
    timeZone,
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
    hourCycle: "h23",
  }).formatToParts(date);
  const p = Object.fromEntries(parts.map((x) => [x.type, x.value]));
  return `${p.year}-${p.month}-${p.day}T${p.hour}:${p.minute}`;
}
/** Resolve wall-clock input in the workspace zone, including DST offsets. Reject a nonexistent local time. */
export function localInputToIso(value: string, timeZone: string): string {
  const wall = Date.parse(`${value}:00Z`);
  if (!Number.isFinite(wall)) throw new Error("Invalid date/time");
  let candidate = wall;
  for (let i = 0; i < 3; i++) {
    const represented = Date.parse(
      `${toLocalInput(new Date(candidate).toISOString(), timeZone)}:00Z`,
    );
    candidate += wall - represented;
  }
  const iso = new Date(candidate).toISOString();
  if (toLocalInput(iso, timeZone) !== value)
    throw new Error("Invalid local date/time");
  return iso;
}
