import {
  CarFront,
  UsersRound,
  Route,
  Wrench,
  ClipboardCheck,
  Fuel,
  Package,
  CalendarClock,
  KeyRound,
  History,
  Repeat2,
  Receipt,
  ShieldCheck,
  type LucideIcon,
} from "lucide-react";
import type { FleetRecord, FleetSettings, Resource } from "@/api/fleet";
import {
  fromCanonical,
  toCanonical,
  toLocalInput,
  localInputToIso,
} from "./units";
export {
  fromCanonical,
  toCanonical,
  toLocalInput,
  localInputToIso,
} from "./units";
import type catalog from "@/locales/en-US/fleet.json";
export type FleetKey = keyof typeof catalog;
export type FieldSpec = {
  name: string;
  type?:
    | "text"
    | "number"
    | "date"
    | "datetime-local"
    | "email"
    | "tel"
    | "textarea"
    | "checkbox"
    | "select"
    | "vehicle"
    | "driver"
    | "organization"
    | "part"
    | "work-order";
  required?: boolean;
  options?: readonly string[];
  default?: string | number | boolean;
  min?: number;
  max?: number;
  advanced?: boolean;
  hint?: FleetKey;
  readOnly?: boolean;
};
export type ColumnSpec = {
  name: string;
  type?:
    | "text"
    | "date"
    | "datetime"
    | "status"
    | "vehicle"
    | "money"
    | "distance"
    | "volume"
    | "boolean"
    | "enum";
  reasons?: boolean;
  secondary?: string;
};
export type ResourceSpec = {
  icon: LucideIcon;
  permission: string;
  fields: FieldSpec[];
  columns: ColumnSpec[];
  editable?: boolean;
  statuses?: string[];
};
export type FormValues = Record<string, string | number | boolean | null>;
const f = (
  name: string,
  type: FieldSpec["type"] = "text",
  extra: Omit<FieldSpec, "name" | "type"> = {},
): FieldSpec => ({ name, type, ...extra });
const c = (
  name: string,
  type: ColumnSpec["type"] = "text",
  secondary?: string,
): ColumnSpec => ({ name, type, secondary });
const note = f("notes", "textarea", { advanced: true });
const vehicle = f("vehicleId", "vehicle", { required: true });
const org = f("unitId", "organization", { advanced: true });
const kinds = [
  "car",
  "van",
  "truck",
  "bus",
  "motorcycle",
  "equipment",
  "other",
];
const energy = ["petrol", "diesel", "electric", "hybrid", "other"];
const vehicleStates = ["ready", "out-of-service", "maintenance", "retired"];
export const resourceSpecs: Record<Resource, ResourceSpec> = {
  "maintenance-rules": {
    icon: Repeat2, permission: "Maintain", editable: true,
    statuses: ["enabled", "paused", "due"],
    columns: [c("name"), c("vehicleId", "vehicle"), c("enabled", "boolean"),
      c("nextDueDate", "date"), c("nextDueOdometerKm", "distance"), c("nextDueEngineHours"),
      { ...c("dueReasons"), reasons: true }, c("activeWorkOrderReference")],
    fields: [vehicle, f("name", "text", { required: true }),
      f("intervalDays", "number", { min: 1 }), f("intervalKm", "number", { min: 0.001 }),
      f("intervalEngineHours", "number", { min: 0.001 }),
      f("priority", "select", { options: ["low", "normal", "high", "critical"], default: "normal" }),
      f("enabled", "checkbox", { default: true }),
      f("blocksOperation", "checkbox", { default: false, hint: "maintenance.blockHint" }),
      f("nextDueDate", "date", { advanced: true }),
      f("nextDueOdometerKm", "number", { min: 0, advanced: true }),
      f("nextDueEngineHours", "number", { min: 0, advanced: true })],
  },
  expenses: {
    icon: Receipt, permission: "Manage", editable: true,
    columns: [c("category", "enum", "reference"), c("vehicleId", "vehicle"),
      c("incurredOn", "date"), c("amount", "money"), c("vendor")],
    fields: [vehicle, f("category", "select", { required: true, default: "other",
      options: ["insurance", "registration", "tolls", "parking", "lease", "acquisition", "other"] }),
      f("incurredOn", "date", { required: true }), f("amount", "number", { required: true, min: 0.001, hint: "expenses.amountHint" }),
      f("currency", "text", { required: true, readOnly: true }), f("vendor"), f("reference"), note],
  },
  warranties: {
    icon: ShieldCheck, permission: "Maintain", editable: true,
    statuses: ["scheduled", "active", "expiring", "expired"],
    columns: [c("title", "text", "provider"), c("scope", "enum", "partName"), c("vehicleId", "vehicle"),
      c("status", "status"), c("expiresOn", "date"), c("remainingKm", "distance"),
      { ...c("warnings"), reasons: true }],
    fields: [f("scope", "select", { required: true, options: ["vehicle", "part"], default: "vehicle" }),
      vehicle, f("partId", "part"), f("title", "text", { required: true }),
      f("provider", "text", { required: true }), f("startsOn", "date", { required: true }),
      f("expiresOn", "date"), f("odometerLimitKm", "number", { min: 0 }),
      f("warningKm", "number", { min: 0, default: 1000, advanced: true }),
      f("policyReference", "text", { advanced: true }),
      f("coverageNotes", "textarea", { advanced: true })],
  },
  vehicles: {
    icon: CarFront,
    permission: "Manage",
    editable: true,
    statuses: vehicleStates,
    columns: [
      c("code", "text", "registration"),
      c("make", "text", "model"),
      c("technicalStatus", "status"),
      c("odometerKm", "distance"),
      c("registrationExpiry", "date"),
    ],
    fields: [
      f("code", "text", { required: true }),
      f("registration", "text", { required: true }),
      f("make", "text", { required: true }),
      f("model", "text", { required: true }),
      f("year", "number", {
        required: true,
        min: 1900,
        max: new Date().getUTCFullYear() + 2,
        default: new Date().getUTCFullYear(),
      }),
      f("kind", "select", { options: kinds, default: "car" }),
      f("fuelType", "select", { options: energy, default: "petrol" }),
      f("odometerKm", "number", { default: 0, min: 0 }),
      f("technicalStatus", "select", {
        options: vehicleStates,
        default: "ready",
      }),
      f("ownership", "select", {
        options: ["owned", "leased", "rented"],
        default: "owned",
        advanced: true,
      }),
      f("engineHours", "number", { default: 0, min: 0, advanced: true }),
      f("seats", "number", { min: 0, max: 200, default: 5, advanced: true }),
      f("registrationExpiry", "date", { advanced: true }),
      f("insuranceExpiry", "date", { advanced: true }),
      org,
      note,
    ],
  },
  drivers: {
    icon: UsersRound,
    permission: "Manage",
    editable: true,
    columns: [
      c("name", "text", "phone"),
      c("licenseNumber", "text", "licenseCategories"),
      c("licenseExpiry", "date"),
      c("active", "boolean"),
    ],
    fields: [
      f("name", "text", { required: true }),
      f("licenseNumber", "text", { required: true }),
      f("licenseCategories", "text", { required: true }),
      f("licenseExpiry", "date", { required: true }),
      f("phone", "tel"),
      f("email", "email"),
      f("active", "checkbox", { default: true }),
      org,
    ],
  },
  trips: {
    icon: Route,
    permission: "Dispatch",
    statuses: [
      "pending-approval",
      "approved",
      "scheduled",
      "in-progress",
      "completed",
      "cancelled",
    ],
    columns: [
      c("title", "text", "reference"),
      c("origin", "text", "destination"),
      c("startUtc", "datetime"),
      c("vehicleId", "vehicle"),
      c("status", "status"),
    ],
    fields: [
      f("title", "text", { required: true }),
      f("origin", "text", { required: true }),
      f("destination", "text", { required: true }),
      f("startUtc", "datetime-local", { required: true }),
      f("endUtc", "datetime-local", { required: true }),
      org,
      note,
    ],
  },
  "work-orders": {
    icon: Wrench,
    permission: "Maintain",
    statuses: ["open", "in-progress", "completed", "cancelled"],
    columns: [
      c("title", "text", "reference"),
      c("vehicleId", "vehicle"),
      c("priority", "status"),
      c("status", "status"),
      c("dueDate", "date"),
      c("actualCost", "money"),
    ],
    fields: [
      vehicle,
      f("title", "text", { required: true }),
      f("priority", "select", {
        default: "normal",
        options: ["low", "normal", "high", "critical"],
      }),
      f("dueDate", "date"),
      f("blocksOperation", "checkbox", { default: true }),
      f("vendorName", "text", { advanced: true }),
      f("estimatedCost", "number", { min: 0, default: 0, advanced: true }),
      note,
    ],
  },
  inspections: {
    icon: ClipboardCheck,
    permission: "Maintain",
    columns: [
      c("vehicleId", "vehicle"),
      c("inspectedOnUtc", "datetime"),
      c("result", "status"),
      c("odometerKm", "distance"),
      c("blocksOperation", "boolean"),
    ],
    fields: [
      vehicle,
      f("odometerKm", "number", { required: true, min: 0 }),
      f("blocksOperation", "checkbox", { default: true }),
      f("createWorkOrder", "checkbox", { default: true }),
      note,
    ],
  },
  "fuel-entries": {
    icon: Fuel,
    permission: "Dispatch",
    columns: [
      c("vehicleId", "vehicle"),
      c("filledOnUtc", "datetime"),
      c("litres", "volume"),
      c("totalCost", "money"),
      c("odometerKm", "distance"),
      c("station"),
    ],
    fields: [
      vehicle,
      f("filledOnUtc", "datetime-local", { required: true }),
      f("odometerKm", "number", { min: 0, required: true }),
      f("litres", "number", { min: 0.001, required: true }),
      f("totalCost", "number", { min: 0, required: true }),
      f("fuelType", "select", {
        options: ["petrol", "diesel", "hybrid", "other"],
        default: "petrol",
      }),
      f("fullTank", "checkbox", { default: true }),
      f("station"),
      note,
    ],
  },
  parts: {
    icon: Package,
    permission: "Maintain",
    editable: true,
    columns: [
      c("name", "text", "sku"),
      c("quantity"),
      c("unit", "enum"),
      c("reorderPoint"),
      c("unitCost", "money"),
      c("location"),
    ],
    fields: [
      f("sku", "text", { required: true }),
      f("name", "text", { required: true }),
      f("unit", "select", {
        options: ["piece", "set", "box", "litre"],
        default: "piece",
      }),
      f("reorderPoint", "number", { min: 0, default: 0 }),
      f("unitCost", "number", { min: 0, default: 0 }),
      f("location"),
      org,
    ],
  },
  "service-plans": {
    icon: CalendarClock,
    permission: "Maintain",
    columns: [
      c("name"),
      c("vehicleId", "vehicle"),
      c("dueDate", "date"),
      c("dueOdometerKm", "distance"),
      c("dueEngineHours"),
      c("completed", "boolean"),
    ],
    fields: [
      vehicle,
      f("name", "text", { required: true }),
      f("dueDate", "date"),
      f("dueOdometerKm", "number", { min: 0 }),
      f("dueEngineHours", "number", { min: 0 }),
    ],
  },
  assignments: {
    icon: KeyRound,
    permission: "Manage",
    columns: [
      c("vehicleId", "vehicle"),
      c("purpose"),
      c("startUtc", "datetime"),
      c("endUtc", "datetime"),
      c("returnedOnUtc", "datetime"),
    ],
    fields: [
      vehicle,
      f("beneficiaryUnitId", "organization", { required: true }),
      f("startUtc", "datetime-local", { required: true }),
      f("endUtc", "datetime-local", { required: true }),
      f("purpose", "textarea"),
    ],
  },
  activity: {
    icon: History,
    permission: "View",
    fields: [],
    columns: [
      c("entityType", "enum"),
      c("action", "enum"),
      c("summary"),
      c("createdOnUtc", "datetime"),
    ],
  },
};
export function fleetKey(key: string): FleetKey {
  return key as FleetKey;
}
export function isResource(value: string): value is Resource {
  return Object.hasOwn(resourceSpecs, value);
}
export function initialValues(
  fields: FieldSpec[],
  settings: FleetSettings,
  record?: FleetRecord,
  vehicleId?: string,
): FormValues {
  return Object.fromEntries(
    fields.map((field) => {
      const raw =
        record?.[field.name] ??
        (field.name === "vehicleId" ? vehicleId : undefined) ??
        field.default ??
        (field.name === "filledOnUtc" ? new Date().toISOString() :
          ["incurredOn", "startsOn"].includes(field.name) ? toLocalInput(new Date().toISOString(), settings.timeZone).slice(0, 10) :
            field.name === "currency" ? settings.currency : "");
      let value: string | number | boolean | null =
        typeof raw === "string" ||
        typeof raw === "number" ||
        typeof raw === "boolean"
          ? raw
          : "";
      if (field.type === "datetime-local" && typeof value === "string" && value)
        value = toLocalInput(value, settings.timeZone);
      if (field.type === "number" && typeof value === "number")
        value = Number(fromCanonical(value, field.name, settings).toFixed(3));
      return [field.name, value];
    }),
  );
}
export function formBody(
  fields: FieldSpec[],
  values: FormValues,
  settings: FleetSettings,
): Record<string, unknown> {
  return Object.fromEntries(
    fields.map((field) => {
      const value = values[field.name];
      if (
        field.required &&
        (value === "" || value === null || value === undefined)
      )
        throw new Error("required");
      if (field.type === "checkbox") return [field.name, Boolean(value)];
      if (value === "" || value === undefined || value === null)
        return [field.name, null];
      if (field.type === "number") {
        const numeric = Number(value);
        if (
          !Number.isFinite(numeric) ||
          (field.min !== undefined && numeric < field.min) ||
          (field.max !== undefined && numeric > field.max)
        )
          throw new Error("number");
        const canonical = toCanonical(numeric, field.name, settings);
        return [
          field.name,
          canonical === numeric ? numeric : Number(canonical.toFixed(3)),
        ];
      }
      if (field.type === "datetime-local")
        return [field.name, localInputToIso(String(value), settings.timeZone)];
      return [field.name, typeof value === "string" ? value.trim() : value];
    }),
  );
}
