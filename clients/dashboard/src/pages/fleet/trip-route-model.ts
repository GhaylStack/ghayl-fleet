export type DraftStop = { latitude: string; longitude: string };
export type PreviewFleetTripRouteRequest = {
  tripRevision: number;
  vehicleId: string;
  vehicleRevision: number;
  stops: { latitude: number; longitude: number }[];
};
type Estimate = {
  status: "ok";
  profile: "driving";
  distanceMetres: number;
  durationSeconds: number;
  datasetRevision: string;
  attribution: string;
};
export type Preview =
  Estimate | { status: "unavailable" | "no-route" | "invalid-stops" };

export function coordinate(raw: string, limit: number) {
  const value = raw
    .trim()
    .replace(/[٠-٩۰-۹]/g, (c) => String(c.charCodeAt(0) & 15))
    .replace("٫", ".")
    .replace("−", "-");
  if (!/^[+-]?(?:\d+(?:\.\d{1,8})?|\.\d{1,8})$/.test(value)) return null;
  const number = Number(value);
  return Math.abs(number) <= limit ? number : null;
}

export function orderedStops(rows: DraftStop[]) {
  if (rows.length < 2 || rows.length > 20) return null;
  const stops: PreviewFleetTripRouteRequest["stops"] = [];
  for (const row of rows) {
    const latitude = coordinate(row.latitude, 90);
    const longitude = coordinate(row.longitude, 180);
    if (latitude == null || longitude == null) return null;
    stops.push({ latitude, longitude });
  }
  return stops;
}

function label(value: unknown, max: number): value is string {
  return (
    typeof value === "string" &&
    !!value.trim() &&
    value.length <= max &&
    !/[\p{Cc}\u202a-\u202e\u2066-\u2069]/u.test(value)
  );
}
function measure(value: unknown): value is number {
  return typeof value === "number" && Number.isFinite(value) && value >= 0;
}

export function readPreview(value: unknown): Preview {
  if (value && typeof value === "object") {
    const {
      status,
      profile,
      distanceMetres,
      durationSeconds,
      datasetRevision,
      attribution,
    } = value as Record<string, unknown>;
    if (status === "no-route" || status === "invalid-stops") return { status };
    if (
      status === "ok" &&
      profile === "driving" &&
      measure(distanceMetres) &&
      measure(durationSeconds) &&
      label(datasetRevision, 128) &&
      label(attribution, 512)
    ) {
      return {
        status,
        profile,
        distanceMetres,
        durationSeconds,
        datasetRevision,
        attribution,
      };
    }
  }
  return { status: "unavailable" };
}
