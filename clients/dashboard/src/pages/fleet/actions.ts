import type { FleetRecord, Resource } from "@/api/fleet";
import type { FieldSpec, FleetKey } from "./model";
export type FleetAction = {
  action: string;
  key: FleetKey;
  permission: string;
  fields: FieldSpec[];
  hint?: FleetKey;
};
const reason: FieldSpec = {
  name: "reason",
  type: "textarea",
  hint: "action.reasonHint",
};
const odometer: FieldSpec = {
  name: "odometerKm",
  type: "number",
  required: true,
  min: 0,
};
export function recordActions(
  resource: Resource,
  row: FleetRecord,
): FleetAction[] {
  const actions: FleetAction[] = [];
  if (resource === "maintenance-rules")
    actions.push({ action: row.enabled ? "pause" : "resume",
      key: row.enabled ? "action.pause" : "action.resume", permission: "Maintain", fields: [],
      hint: row.enabled ? "maintenance.pauseHint" : "maintenance.resumeHint" });
  if (resource === "trips") {
    if (row.status === "pending-approval")
      actions.push({
        action: "approve",
        key: "action.approve",
        permission: "Approve",
        fields: [],
      });
    if (["approved", "scheduled"].includes(String(row.status)))
      actions.push({
        action: "schedule",
        key: "action.schedule",
        permission: "Dispatch",
        fields: [
          { name: "vehicleId", type: "vehicle", required: true },
          { name: "driverId", type: "driver" },
        ],
        hint: "action.scheduleHint",
      });
    if (row.status === "scheduled")
      actions.push({
        action: "start",
        key: "action.start",
        permission: "Dispatch",
        fields: [odometer],
      });
    if (row.status === "in-progress")
      actions.push({
        action: "complete",
        key: "action.complete",
        permission: "Dispatch",
        fields: [odometer, { name: "notes", type: "textarea" }],
      });
    if (
      ["pending-approval", "approved", "scheduled"].includes(String(row.status))
    )
      actions.push({
        action: "cancel",
        key: "action.cancel",
        permission: "Dispatch",
        fields: [{ ...reason, required: true }],
      });
  }
  if (resource === "work-orders") {
    if (row.status === "open")
      actions.push({
        action: "start",
        key: "action.start",
        permission: "Maintain",
        fields: [],
      });
    if (["open", "in-progress"].includes(String(row.status))) {
      actions.push({
        action: "complete",
        key: "action.complete",
        permission: "Maintain",
        fields: [
          { name: "actualCost", type: "number", min: 0, required: true },
          odometer,
          { name: "engineHours", type: "number", min: 0, hint: "maintenance.completionHoursHint" },
          { name: "safetyCheckPassed", type: "checkbox", default: false },
          { name: "notes", type: "textarea" },
        ],
        hint: "action.completeMaintenanceHint",
      });
      actions.push({
        action: "cancel",
        key: "action.cancel",
        permission: "Maintain",
        fields: [{ ...reason, required: true }],
      });
    }
  }
  if (resource === "service-plans" && !row.completed)
    actions.push({
      action: "complete",
      key: "action.completeReminder",
      permission: "Maintain",
      fields: [],
    });
  if (resource === "assignments" && !row.returnedOnUtc)
    actions.push({
      action: "return",
      key: "action.return",
      permission: "Manage",
      fields: [],
    });
  if (resource === "parts")
    actions.push({
      action: "movements",
      key: "action.movement",
      permission: "Maintain",
      fields: [
        {
          name: "type",
          type: "select",
          options: ["receipt", "issue", "return", "adjustment"],
          default: "receipt",
          required: true,
        },
        { name: "quantity", type: "number", required: true },
        { name: "unitCost", type: "number", min: 0 },
        { name: "workOrderId", type: "work-order" },
        { name: "reason", type: "textarea", required: true },
      ],
    });
  return actions;
}
