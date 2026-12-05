import { useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { Building2, CheckCircle2, CircleUserRound, ClipboardCheck, FileUp, Plus, UsersRound } from "lucide-react";
import { fleetList, fleetWrite, type FleetSettings } from "@/api/fleet";
import { useAuth } from "@/auth/use-auth";
import { Button } from "@/components/ui/button";
import { EntityPageHeader } from "@/components/list/entity-shell";
import { FleetError, FleetFields, FleetLoading, FleetSection, SavingButton, ValueLabel } from "./ui";
import { useFleet } from "./context";
import { fleetKey, formBody, initialValues, type FieldSpec } from "./model";
import { ResourceEditor } from "./editor";
import { ImportDialog } from "./import-dialog";
import { fleetPreferenceKey, readFleetPreference, writeFleetPreference } from "./preferences";

const setupFields: FieldSpec[] = [
  { name: "workspaceName", required: true }, { name: "currency", required: true },
  { name: "timeZone", required: true },
  { name: "distanceUnit", type: "select", options: ["km", "mi"], default: "km", required: true },
  { name: "volumeUnit", type: "select", options: ["litre", "gallon"], default: "litre", required: true },
  { name: "requireTripApproval", type: "checkbox", hint: "settings.approvalHint" },
  { name: "requireDriverAssignment", type: "checkbox", hint: "settings.driverHint" },
];
type SetupProgress = { step: number; saved: boolean; complete: boolean };
function restoreProgress(value: unknown): SetupProgress {
  if (!value || typeof value !== "object") return { step: 1, saved: false, complete: false };
  const item = value as Partial<SetupProgress>;
  return { step: [1, 2, 3].includes(Number(item.step)) ? Number(item.step) : 1,
    saved: item.saved === true, complete: item.complete === true };
}
export function FleetSetup() {
  const { t } = useTranslation("fleet");
  const { tenant, settings, can } = useFleet();
  const { user } = useAuth();
  const navigate = useNavigate();
  const client = useQueryClient();
  const key = fleetPreferenceKey(tenant, user?.id, "setup");
  const [progress, setProgress] = useState(() => restoreProgress(readFleetPreference(key)));
  const [localFailed, setLocalFailed] = useState(false);
  const [values, setValues] = useState(() => initialValues(setupFields, settings, { id: "settings", ...settings }));
  const [mode, setMode] = useState(settings.mode);
  const [adding, setAdding] = useState(false);
  const [importing, setImporting] = useState(false);
  const [validation, setValidation] = useState("");
  const vehicles = useQuery({ queryKey: ["fleet", tenant, "setup-vehicles"], queryFn: () => fleetList("vehicles", { pageSize: 1 }) });
  const count = vehicles.data?.totalCount ?? 0;
  const advance = (step: number, extra: Partial<SetupProgress> = {}) => {
    const next = { ...progress, ...extra, step };
    setProgress(next);
    setLocalFailed(!writeFleetPreference(key, next));
  };
  const save = useMutation({
    mutationFn: (body: object) => fleetWrite<FleetSettings>("settings", body, "PUT"),
    onSuccess: async () => { await client.invalidateQueries({ queryKey: ["fleet", tenant] }); advance(2, { saved: true }); },
  });
  const submit = (event: React.FormEvent) => {
    event.preventDefault(); setValidation("");
    try { save.mutate({ ...settings, ...formBody(setupFields, values, settings), mode, revision: settings.revision }); }
    catch { setValidation(t("common.validation")); }
  };
  return <div className="space-y-5">
    <EntityPageHeader icon={ClipboardCheck} title={t("setup.title")} description={t("setup.description")}>
      <Button asChild variant="outline" size="sm"><Link to="/">{t("setup.later")}</Link></Button>
    </EntityPageHeader>
    <nav aria-label={t("setup.steps")} className="grid grid-cols-3 gap-2">
      {[1, 2, 3].map(step => <button key={step} type="button" aria-current={progress.step === step ? "step" : undefined}
        disabled={step > progress.step && (step === 2 ? !progress.saved && can("Settings") : !count)}
        onClick={() => advance(step)} className={`rounded-xl border p-3 text-start text-sm ${progress.step === step ? "border-[var(--color-primary)] bg-[var(--color-primary-soft)]" : "border-[var(--color-border)] bg-[var(--color-card)]"}`}>
        <span className="mb-1 block text-xs text-[var(--color-muted-foreground)]">{step}</span>{t(fleetKey(`setup.step${step}`))}
      </button>)}
    </nav>
    {localFailed && <p role="status" className="text-xs text-[var(--color-muted-foreground)]">{t("setup.localUnavailable")}</p>}
    {progress.step === 1 && <form onSubmit={submit} className="space-y-5">
      <FleetSection title={t("settings.profile")}>
        <div className="grid gap-3 md:grid-cols-3">{[{ value: "personal", Icon: CircleUserRound }, { value: "team", Icon: UsersRound }, { value: "organization", Icon: Building2 }].map(({ value, Icon }) => <label key={value} className={`cursor-pointer rounded-xl border p-4 ${mode === value ? "border-[var(--color-primary)] bg-[var(--color-primary-soft)]" : "border-[var(--color-border)]"}`}>
          <span className="flex items-center justify-between"><Icon className="size-5" /><input type="radio" name="fleet-setup-mode" value={value} checked={mode === value} disabled={!can("Settings") || save.isPending} onChange={() => {
            setMode(value); if (value === "personal") setValues(previous => ({ ...previous, requireTripApproval: false, requireDriverAssignment: false }));
          }} /></span><span className="mt-3 block font-semibold"><ValueLabel value={value} /></span><span className="mt-2 block text-xs leading-relaxed text-[var(--color-muted-foreground)]">{t(fleetKey(`settings.${value}Body`))}</span>
        </label>)}</div>
      </FleetSection>
      <FleetSection title={t("settings.measurements")}><FleetFields fields={setupFields} values={values} disabled={!can("Settings") || save.isPending} onChange={(field, value) => setValues(previous => ({ ...previous, [field]: value }))} /></FleetSection>
      {validation && <FleetError error={validation} />}{save.isError && <FleetError error={save.error} />}
      <div className="flex justify-end">{can("Settings") ? <SavingButton pending={save.isPending} label="setup.saveContinue" /> : <Button type="button" onClick={() => advance(2)}>{t("setup.continue")}</Button>}</div>
    </form>}
    {progress.step === 2 && <FleetSection title={t("setup.vehiclesTitle")}>
      <p className="mb-5 text-sm leading-relaxed text-[var(--color-muted-foreground)]">{t("setup.vehiclesBody")}</p>
      {vehicles.isPending ? <FleetLoading /> : vehicles.isError ? <FleetError error={vehicles.error} retry={() => void vehicles.refetch()} /> : <p role="status" className="mb-5 flex items-center gap-2 text-sm"><CheckCircle2 className="size-5 text-[var(--color-primary)]" />{t("setup.vehicleCount", { count })}</p>}
      {can("Manage") ? <div className="flex flex-wrap gap-3"><Button onClick={() => setAdding(true)}><Plus className="size-4" />{t("vehicles.add")}</Button><Button variant="outline" onClick={() => setImporting(true)}><FileUp className="size-4" />{t("import.title")}</Button></div> : <p className="text-sm">{t("setup.needManager")}</p>}
      <div className="mt-6 flex justify-end"><Button disabled={!count || vehicles.isError} onClick={() => advance(3)}>{t("setup.continue")}</Button></div>
    </FleetSection>}
    {progress.step === 3 && <>
      <FleetSection title={t("setup.readyTitle")}><p className="text-sm leading-relaxed">{t("setup.readyBody", { count })}</p>
        <div className="mt-5 flex flex-wrap gap-3">
          {can("Manage") && settings.mode !== "personal" && <Button asChild variant="outline"><Link to="/fleet/drivers?add=1">{t("drivers.add")}</Link></Button>}
          {user?.permissions.includes("Permissions.Users.Create") && settings.mode !== "personal" && <Button asChild variant="outline"><Link to="/identity/users">{t("setup.team")}</Link></Button>}
          {can("Maintain") && <Button asChild variant="outline"><Link to="/fleet/maintenance-rules?add=1">{t("maintenance-rules.add")}</Link></Button>}
        </div><p className="mt-5 text-xs leading-relaxed text-[var(--color-muted-foreground)]">{t("setup.optionalSteps")}</p>
      </FleetSection>
      <div className="flex justify-end"><Button disabled={!count} onClick={() => { advance(3, { complete: true }); navigate("/"); }}>{t("setup.finish")}</Button></div>
    </>}
    {adding && <ResourceEditor resource="vehicles" onClose={() => setAdding(false)} />}
    {importing && <ImportDialog onClose={() => setImporting(false)} />}
  </div>;
}
