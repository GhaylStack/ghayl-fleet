import { useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import {
  Building2,
  CircleUserRound,
  Settings2,
  Sparkles,
  UsersRound,
} from "lucide-react";
import { toast } from "sonner";
import { fleetWrite, type FleetSettings } from "@/api/fleet";
import { EntityPageHeader } from "@/components/list/entity-shell";
import { fleetKey, formBody, initialValues, type FieldSpec } from "./model";
import { FleetError, FleetFields, FleetSection, SavingButton } from "./ui";
import { useFleet } from "./context";
const fields: FieldSpec[] = [
  { name: "workspaceName", required: true },
  { name: "currency", required: true },
  { name: "timeZone", required: true },
  {
    name: "distanceUnit",
    type: "select",
    options: ["km", "mi"],
    default: "km",
    required: true,
  },
  {
    name: "volumeUnit",
    type: "select",
    options: ["litre", "gallon"],
    default: "litre",
    required: true,
  },
  { name: "dueSoonDays", type: "number", min: 1, max: 365, required: true },
  {
    name: "requireTripApproval",
    type: "checkbox",
    hint: "settings.approvalHint",
  },
  {
    name: "requireDriverAssignment",
    type: "checkbox",
    hint: "settings.driverHint",
  },
];
export function FleetSettingsPage() {
  const { settings } = useFleet();
  return <SettingsEditor key={settings.revision} settings={settings} />;
}
function SettingsEditor({ settings }: { settings: FleetSettings }) {
  const { t } = useTranslation("fleet");
  const { tenant, can } = useFleet();
  const client = useQueryClient();
  const [values, setValues] = useState(() =>
    initialValues(fields, settings, { id: "settings", ...settings }),
  );
  const [mode, setMode] = useState(settings.mode);
  const [validation, setValidation] = useState("");
  const mutation = useMutation({
    mutationFn: (body: object) =>
      fleetWrite<FleetSettings>("settings", body, "PUT"),
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: ["fleet", tenant] });
      toast.success(t("common.saved"));
    },
  });
  const submit = (event: React.FormEvent) => {
    event.preventDefault();
    setValidation("");
    try {
      const body = formBody(fields, values, settings);
      const currency = String(body.currency).toUpperCase();
      if (!/^[A-Z]{3}$/.test(currency)) throw new Error("Currency");
      new Intl.NumberFormat("en", { style: "currency", currency });
      new Intl.DateTimeFormat("en", {
        timeZone: String(body.timeZone),
      }).format();
      mutation.mutate({ ...body, currency, mode, revision: settings.revision });
    } catch {
      setValidation(t("common.validation"));
    }
  };
  return (
    <div className="space-y-6">
      <EntityPageHeader
        icon={Settings2}
        title={t("settings.title")}
        description={t("settings.description")}
      />
      <form onSubmit={submit} className="space-y-5">
        <fieldset disabled={!can("Settings") || mutation.isPending}>
          <legend className="mb-3 text-sm font-semibold">
            {t("field.mode")}
          </legend>
          <div className="grid gap-3 md:grid-cols-3">
            {[
              { mode: "personal", icon: CircleUserRound },
              { mode: "team", icon: UsersRound },
              { mode: "organization", icon: Building2 },
            ].map(({ mode: value, icon: Icon }) => (
              <label
                key={value}
                className={`cursor-pointer rounded-xl border p-5 transition-colors ${mode === value ? "border-[var(--color-primary)] bg-[var(--color-primary-soft)]" : "border-[var(--color-border)] bg-[var(--color-card)]"}`}
              >
                <div className="flex items-center justify-between">
                  <Icon className="size-5 text-[var(--color-primary)]" />
                  <input
                    type="radio"
                    name="fleet-mode"
                    value={value}
                    checked={mode === value}
                    onChange={() => setMode(value)}
                    className="accent-[var(--color-primary)]"
                  />
                </div>
                <p className="mt-3 font-semibold">
                  {t(fleetKey(`value.${value}`))}
                </p>
                <p className="mt-2 text-xs leading-relaxed text-[var(--color-muted-foreground)]">
                  {t(fleetKey(`settings.${value}Body`))}
                </p>
              </label>
            ))}
          </div>
        </fieldset>
        <FleetSection title={t("settings.measurements")}>
          <FleetFields
            fields={fields.filter((field) => field.type !== "checkbox")}
            values={values}
            onChange={(key, value) =>
              setValues((previous) => ({ ...previous, [key]: value }))
            }
            disabled={!can("Settings") || mutation.isPending}
          />
        </FleetSection>
        <FleetSection title={t("settings.controls")}>
          <FleetFields
            fields={fields.filter((field) => field.type === "checkbox")}
            values={values}
            onChange={(key, value) =>
              setValues((previous) => ({ ...previous, [key]: value }))
            }
            disabled={!can("Settings") || mutation.isPending}
          />
        </FleetSection>
        {validation && <FleetError error={validation} />}
        {mutation.isError && <FleetError error={mutation.error} />}
        {can("Settings") && (
          <div className="flex justify-end">
            <SavingButton pending={mutation.isPending} />
          </div>
        )}
      </form>
      <FleetSection>
        <div className="flex items-start gap-4">
          <Sparkles className="size-6 shrink-0 text-[var(--color-primary)]" />
          <div>
            <h2 className="font-semibold">{t("settings.integrationTitle")}</h2>
            <p className="mt-2 max-w-3xl text-sm leading-relaxed text-[var(--color-muted-foreground)]">
              {t("settings.integrationBody")}
            </p>
            <p className="mt-3 text-xs font-semibold text-[var(--color-muted-foreground)]">
              {t("settings.notConnected")}
            </p>
          </div>
        </div>
      </FleetSection>
    </div>
  );
}
