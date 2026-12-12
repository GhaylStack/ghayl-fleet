import { useRef, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import { Plus, Trash2 } from "lucide-react";
import {
  fleetWrite,
  fleetRuleForWorkOrder,
  type FleetRecord,
  type InspectionItem,
  type Resource,
} from "@/api/fleet";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { fleetKey, formBody, initialValues, resourceSpecs, toLocalInput } from "./model";
import type { FleetAction } from "./actions";
import { FleetError, FleetFields, SavingButton } from "./ui";
import { useFleetError } from "./hooks";
import { useFleet } from "./context";
import { TripCheckpoint } from "./trip-checkpoint";
import { useTripCheckpoint } from "./use-trip-checkpoint";
import { writeDraft } from "@/lib/trip-drafts";

type CheckRow = InspectionItem & { key: string };

// These dialogs are conditionally mounted by several different controls.
// Radix has no DialogTrigger here, so remember the actual keyboard opener.
function useDialogFocus() {
  const opener = useRef<HTMLElement | null>(null);
  return {
    onOpenAutoFocus() {
      const active = document.activeElement;
      opener.current = active instanceof HTMLElement && active !== document.body ? active : null;
    },
    onCloseAutoFocus(event: Event) {
      if (!opener.current?.isConnected) return;
      event.preventDefault();
      opener.current.focus();
    },
  };
}

export function ResourceEditor({
  resource,
  record,
  vehicleId,
  onClose,
}: {
  resource: Resource;
  record?: FleetRecord;
  vehicleId?: string;
  onClose: () => void;
}) {
  const { settings, tenant } = useFleet();
  const focus = useDialogFocus();
  const { t } = useTranslation("fleet");
  const client = useQueryClient();
  const describe = useFleetError();
  const baseFields = resourceSpecs[resource].fields;
  const [values, setValues] = useState(() =>
    initialValues(baseFields, settings, record, vehicleId),
  );
  const fields = baseFields
    .filter(field => resource !== "warranties" || field.name !== "partId" || values.scope === "part")
    .filter(field => resource !== "maintenance-rules" ||
      !({ nextDueDate: "intervalDays", nextDueOdometerKm: "intervalKm", nextDueEngineHours: "intervalEngineHours" } as Record<string, string>)[field.name] ||
      Number(values[({ nextDueDate: "intervalDays", nextDueOdometerKm: "intervalKm", nextDueEngineHours: "intervalEngineHours" } as Record<string, string>)[field.name]]) > 0)
    .map(field => resource === "warranties" && ["vehicleId", "partId"].includes(field.name)
      ? { ...field, required: field.name === "partId" ? values.scope === "part" : values.scope === "vehicle" }
      : resource === "maintenance-rules" && record && field.name === "vehicleId" ? { ...field, readOnly: true } : field);
  const [checks, setChecks] = useState<CheckRow[]>(() =>
    ["tyres", "brakes", "lights", "fluids", "safety", "body"].map((key) => ({
      key,
      label: t(fleetKey(`inspection.${key}`)),
      result: "",
      notes: "",
    })),
  );
  const [validation, setValidation] = useState("");
  const mutation = useMutation({
    mutationFn: (body: object) =>
      fleetWrite(
        record ? `${resource}/${record.id}` : resource,
        body,
        record ? "PUT" : "POST",
      ),
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: ["fleet", tenant] });
      toast.success(t("common.saved"));
      onClose();
    },
  });
  const submit = (event: React.FormEvent) => {
    event.preventDefault();
    setValidation("");
    try {
      const body = formBody(fields, values, settings);
      if (resource === "warranties") {
        if (body.scope === "vehicle") body.partId = null;
        if ((!body.expiresOn && body.odometerLimitKm == null) ||
          (body.odometerLimitKm != null && !body.vehicleId)) {
          setValidation(t("warranties.boundsRequired")); return;
        }
        if (body.expiresOn && String(body.expiresOn) < String(body.startsOn)) {
          setValidation(t("warranties.dateOrder")); return;
        }
      }
      if (resource === "maintenance-rules" &&
        ![body.intervalDays, body.intervalKm, body.intervalEngineHours].some(value => Number(value) > 0)) {
        setValidation(t("maintenance.intervalRequired")); return;
      }
      if (resource === "expenses" && String(body.incurredOn) > toLocalInput(new Date().toISOString(), settings.timeZone).slice(0, 10)) {
        setValidation(t("expenses.futureDate")); return;
      }
      if (record) {
        body.revision = record.revision;
        const original = initialValues(fields, settings, record);
        fields
          .filter((field) => field.type === "number")
          .forEach((field) => {
            if (String(values[field.name]) === String(original[field.name]))
              body[field.name] = record[field.name];
          });
      }
      if (resource === "inspections") {
        if (
          !checks.length ||
          checks.some((check) => !check.label.trim() || !check.result)
        ) {
          setValidation(t("inspection.completeAll"));
          return;
        }
        if (
          checks.every((check) => check.result === "not-applicable") ||
          checks.some(
            (check) => check.result === "fail" && !check.notes?.trim(),
          )
        ) {
          setValidation(t("inspection.explainFailures"));
          return;
        }
        if (
          checks.some((check) => check.result === "fail") &&
          body.blocksOperation &&
          !body.createWorkOrder
        ) {
          setValidation(t("inspection.failureWorkOrder"));
          return;
        }
        body.items = checks.map(({ label, result, notes }) => ({
          label: label.trim(),
          result,
          notes: notes?.trim() || null,
        }));
      }
      if (
        typeof body.startUtc === "string" &&
        typeof body.endUtc === "string" &&
        body.endUtc <= body.startUtc
      ) {
        setValidation(t("reports.invalidDates"));
        return;
      }
      if (
        resource === "service-plans" &&
        !body.dueDate &&
        body.dueOdometerKm == null &&
        body.dueEngineHours == null
      ) {
        setValidation(t("common.validation"));
        return;
      }
      mutation.mutate(body);
    } catch {
      setValidation(t("common.validation"));
    }
  };
  const updateCheck = (key: string, patch: Partial<CheckRow>) =>
    setChecks((previous) =>
      previous.map((check) =>
        check.key === key ? { ...check, ...patch } : check,
      ),
    );
  return (
    <Dialog
      open
      onOpenChange={(open) => {
        if (!open && !mutation.isPending) onClose();
      }}
    >
      <DialogContent {...focus} className="max-h-[calc(100dvh-2rem)] overflow-y-auto sm:max-w-2xl">
        <DialogHeader>
          <DialogTitle>
            {t(fleetKey(`${resource}.${record ? "edit" : "add"}`))}
          </DialogTitle>
          <DialogDescription>
            {t(fleetKey(`${resource}.description`))}
          </DialogDescription>
        </DialogHeader>
        <form onSubmit={submit}>
          <div className="fleet-form-body space-y-5">
            {resource === "maintenance-rules" && <p className="text-sm leading-relaxed text-[var(--color-muted-foreground)]">{t("maintenance.thresholdHint")}</p>}
            {resource === "warranties" && <p className="text-sm leading-relaxed text-[var(--color-muted-foreground)]">{t("warranties.boundsHint")}</p>}
            <FleetFields
              scopePermission={resourceSpecs[resource].permission}
              fields={fields.filter((field) => !field.advanced)}
              values={values}
              onChange={(key, value) =>
                setValues((previous) => ({ ...previous, [key]: value }))
              }
              disabled={mutation.isPending}
            />
            {fields.some((field) => field.type === "datetime-local") && (
              <p className="text-xs text-[var(--color-muted-foreground)]">
                {t("common.inWorkspaceTime", { timeZone: settings.timeZone })}
              </p>
            )}
            {resource === "inspections" && (
              <fieldset className="space-y-3">
                <legend className="mb-2 text-sm font-semibold">
                  {t("inspection.checklist")}
                </legend>
                <p className="text-xs leading-relaxed text-[var(--color-muted-foreground)]">
                  {t("inspection.failureHint")}
                </p>
                {checks.map((check, index) => (
                  <div
                    key={check.key}
                    className="space-y-2 rounded-lg border border-[var(--color-border)] p-3"
                  >
                    <div className="flex flex-wrap gap-2">
                      <Input
                        required
                        className="min-w-36 flex-1"
                        aria-label={`${t("inspection.itemLabel")} ${index + 1}`}
                        value={check.label}
                        maxLength={200}
                        onChange={(e) =>
                          updateCheck(check.key, { label: e.target.value })
                        }
                      />
                      <select
                        required
                        className="fleet-input w-auto"
                        aria-label={`${check.label} ${t("field.result")}`}
                        value={check.result}
                        onChange={(e) =>
                          updateCheck(check.key, { result: e.target.value })
                        }
                      >
                        <option value="">{t("inspection.chooseResult")}</option>
                        {["pass", "fail", "not-applicable"].map((result) => (
                          <option key={result} value={result}>
                            {t(fleetKey(`value.${result}`))}
                          </option>
                        ))}
                      </select>
                      <Button
                        type="button"
                        variant="ghost"
                        size="icon"
                        disabled={checks.length === 1}
                        aria-label={t("inspection.removeItem")}
                        onClick={() =>
                          setChecks((previous) =>
                            previous.filter((item) => item.key !== check.key),
                          )
                        }
                      >
                        <Trash2 className="size-4" />
                      </Button>
                    </div>
                    <Input
                      required={check.result === "fail"}
                      aria-label={`${t("inspection.itemNotes")} ${index + 1}`}
                      placeholder={t("inspection.itemNotes")}
                      maxLength={1000}
                      value={check.notes ?? ""}
                      onChange={(e) =>
                        updateCheck(check.key, { notes: e.target.value })
                      }
                    />
                  </div>
                ))}
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  disabled={checks.length >= 100}
                  onClick={() =>
                    setChecks((previous) => [
                      ...previous,
                      {
                        key: crypto.randomUUID(),
                        label: "",
                        result: "",
                        notes: "",
                      },
                    ])
                  }
                >
                  <Plus className="size-4" />
                  {t("inspection.addItem")}
                </Button>
              </fieldset>
            )}
            {fields.some((field) => field.advanced) && (
              <details className="rounded-lg border border-[var(--color-border)] p-4">
                <summary className="cursor-pointer text-sm font-medium">
                  {t("common.optional")}
                </summary>
                <div className="pt-4">
                  <FleetFields
                    scopePermission={resourceSpecs[resource].permission}
                    fields={fields.filter((field) => field.advanced)}
                    values={values}
                    onChange={(key, value) =>
                      setValues((previous) => ({ ...previous, [key]: value }))
                    }
                    disabled={mutation.isPending}
                  />
                </div>
              </details>
            )}
            {validation && <FleetError error={validation} />}
            {mutation.isError && (
              <FleetError error={describe(mutation.error)} />
            )}
          </div>
          <DialogFooter>
            <Button
              type="button"
              variant="outline"
              onClick={onClose}
              disabled={mutation.isPending}
            >
              {t("common.cancel")}
            </Button>
            <SavingButton pending={mutation.isPending} />
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
export function ActionDialog({
  resource,
  record,
  action,
  onClose,
}: {
  resource: Resource;
  record: FleetRecord;
  action: FleetAction;
  onClose: () => void;
}) {
  const { settings, tenant } = useFleet();
  const focus = useDialogFocus();
  const { t } = useTranslation("fleet");
  const client = useQueryClient();
  const tripAction = resource === "trips" && ["start", "complete"].includes(action.action);
  const checkpoint = useTripCheckpoint(record, action.action, tripAction);
  const checksRule = resource === "work-orders" && action.action === "complete";
  const linkedRule = useQuery({
    queryKey: ["fleet", tenant, "work-order-rule", "Permissions.Fleet.Maintain", record.id],
    queryFn: () => fleetRuleForWorkOrder(String(record.vehicleId), record.id),
    enabled: checksRule,
  });
  const fields = action.fields.map((field) =>
    field.name === "driverId"
      ? { ...field, required: settings.requireDriverAssignment }
      : field.name === "engineHours" ? { ...field, required: Boolean(linkedRule.data?.intervalEngineHours) }
      : field.name === "quantity"
        ? { ...field }
        : field,
  );
  const [values, setValues] = useState(() =>
    initialValues(
      fields,
      settings,
      action.action === "schedule" ? record : undefined,
    ),
  );
  const [validation, setValidation] = useState("");
  const mutation = useMutation({
    // A paused mutation would send itself on reconnect. Trip readings require an online click.
    ...(tripAction ? { networkMode: "always" as const, retry: false } : {}),
    mutationFn: (body: object) => {
      if (tripAction && (!navigator.onLine || !checkpoint.current())) throw new Error();
      return fleetWrite(`${resource}/${record.id}/${action.action}`, body);
    },
    onSuccess: async () => {
      if (checkpoint.key) writeDraft(checkpoint.key, null);
      await client.invalidateQueries({ queryKey: ["fleet", tenant] });
      toast.success(t("common.updated"));
      onClose();
    },
  });
  const submit = (event: React.FormEvent) => {
    event.preventDefault();
    if (checkpoint.blocked || mutation.isPending) return;
    if (checksRule && (linkedRule.isPending || linkedRule.isError)) return;
    setValidation("");
    try {
      const body = formBody(fields, values, settings);
      if (
        resource === "parts" &&
        !["issue", "return"].includes(String(body.type))
      )
        body.workOrderId = null;
      if (
        resource === "parts" &&
        body.type !== "adjustment" &&
        Number(body.quantity) <= 0
      ) {
        setValidation(t("common.validation"));
        return;
      }
      if (
        resource === "work-orders" &&
        action.action === "complete" &&
        record.blocksOperation &&
        !body.safetyCheckPassed
      ) {
        setValidation(t("action.completeMaintenanceHint"));
        return;
      }
      mutation.mutate({ ...body, revision: record.revision });
    } catch {
      setValidation(t("common.validation"));
    }
  };
  return (
    <Dialog
      open
      onOpenChange={(open) => {
        if (!open && !mutation.isPending) onClose();
      }}
    >
      <DialogContent {...focus} className="max-h-[calc(100dvh-2rem)] overflow-y-auto sm:max-w-xl">
        <DialogHeader>
          <DialogTitle>{t(action.key)}</DialogTitle>
          <DialogDescription>
            {action.hint
              ? t(action.hint)
              : String(
                  record.title ?? record.name ?? record.reference ?? record.id,
                )}
          </DialogDescription>
        </DialogHeader>
        <form onSubmit={submit}>
          <div className="fleet-form-body space-y-4">
            {checksRule && linkedRule.isError && <FleetError error={linkedRule.error} retry={() => void linkedRule.refetch()} />}
            {linkedRule.data?.intervalEngineHours && <p className="text-sm text-[var(--color-muted-foreground)]">{t("maintenance.hoursRequired", { name: linkedRule.data.name })}</p>}
            <FleetFields
              scopePermission={action.permission}
              fields={fields.filter(
                (field) =>
                  field.name !== "workOrderId" ||
                  ["issue", "return"].includes(String(values.type)),
              )}
              values={values}
              onChange={(key, value) =>
                setValues((previous) => ({ ...previous, [key]: value }))
              }
              disabled={mutation.isPending}
            />
            {checkpoint.key && (
              <TripCheckpoint
                key={checkpoint.key}
                draftKey={checkpoint.key}
                record={record}
                reading={values.odometerKm}
                onUse={(odometerKm) => setValues((previous) => ({ ...previous, odometerKm }))}
                current={checkpoint.current}
                connected={checkpoint.connected}
                pending={mutation.isPending}
              />
            )}
            {validation && <FleetError error={validation} />}
            {mutation.isError && <FleetError error={mutation.error} />}
          </div>
          <DialogFooter>
            <Button
              type="button"
              variant="outline"
              onClick={onClose}
              disabled={mutation.isPending}
            >
              {t("common.cancel")}
            </Button>
            <SavingButton pending={mutation.isPending} disabled={checkpoint.blocked || (checksRule && (linkedRule.isPending || linkedRule.isError))} label="action.confirm" />
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
