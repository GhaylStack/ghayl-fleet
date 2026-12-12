export const statuses = [
  "pending-approval",
  "approved",
  "scheduled",
  "in-progress",
  "completed",
  "cancelled",
] as const;
export type Status = (typeof statuses)[number];
export type Action = "approve" | "schedule" | "start" | "complete";
export type Trip = {
  id: string;
  reference: string;
  title: string;
  revision: number;
  origin: string;
  destination: string;
  startUtc: string;
  endUtc: string;
  status: Status;
  vehicleId?: string | null;
  driverId?: string | null;
  startOdometerKm?: number | null;
  endOdometerKm?: number | null;
};
export function actionFor(
  status: string,
  permissions: readonly string[],
): Action | null {
  if (!permissions.includes("Permissions.Fleet.View")) return null;
  if (status === "pending-approval")
    return permissions.includes("Permissions.Fleet.Approve") ? "approve" : null;
  if (!permissions.includes("Permissions.Fleet.Dispatch")) return null;
  switch (status) {
    case "approved":
      return "schedule";
    case "scheduled":
      return "start";
    case "in-progress":
      return "complete";
    default:
      return null;
  }
}
export function meterText(s: string) {
  return s
    .replace(/[٠-٩]/g, (c) => String(c.charCodeAt(0) - 1632))
    .replace(/[۰-۹]/g, (c) => String(c.charCodeAt(0) - 1776))
    .replace(/[,٫]/g, ".");
}
export function tripCommand(
  trip: Trip,
  permissions: readonly string[],
  input: { vehicleId?: string; driverId?: string; meter?: string } = {},
) {
  const action = actionFor(trip.status, permissions);
  const { revision } = trip;
  if (!action || !Number.isSafeInteger(revision) || revision < 1) return null;
  const path = "fleet/trips/" + encodeURIComponent(trip.id) + "/" + action;
  if (action === "approve") return { path, body: { revision } };
  if (action === "schedule")
    return input.vehicleId
      ? {
          path,
          body: {
            revision,
            vehicleId: input.vehicleId,
            driverId: input.driverId || null,
          },
        }
      : null;
  const value = meterText(input.meter ?? "").trim();
  if (!/^\d{1,9}(\.\d{1,3})?$/.test(value)) return null;
  const odometerKm = Number(value);
  if (odometerKm > 100000000 || odometerKm < (trip.startOdometerKm ?? 0))
    return null;
  return { path, body: { revision, odometerKm } };
}

const next = {
  approve: "approved",
  schedule: "scheduled",
  start: "in-progress",
  complete: "completed",
} as const;
export function acceptedTransition(
  previous: Trip,
  action: Action,
  response: Trip,
) {
  return (
    response?.id === previous.id &&
    response.status === next[action] &&
    Number.isSafeInteger(response.revision) &&
    response.revision > previous.revision
  );
}
