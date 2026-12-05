import { useMemo, useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import { Download, FileUp, LoaderCircle } from "lucide-react";
import { fleetImport, type FleetImportResult } from "@/api/fleet";
import { useAuth } from "@/auth/use-auth";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Field } from "@/components/list/field";
import { downloadFile, vehicleCsvTemplate, readVehicleCsv, inferVehicleMapping, mapVehicleCsv,
  restoreVehicleMapping, validVehicleMapping, vehicleImportFields, requiredVehicleImportFields,
  VehicleMappingError, type VehicleColumnMapping, type VehicleCsvSheet } from "./csv";
import { FleetError, FleetFields } from "./ui";
import { useFleet } from "./context";
import { fleetKey } from "./model";
import { fleetPreferenceKey, readFleetPreference, writeFleetPreference } from "./preferences";

export function ImportDialog({ onClose }: { onClose: () => void }) {
  const { t } = useTranslation("fleet");
  const { tenant } = useFleet();
  const { user } = useAuth();
  const client = useQueryClient();
  const preferenceKey = fleetPreferenceKey(tenant, user?.id, "vehicle-import-columns");
  const [sheet, setSheet] = useState<VehicleCsvSheet | null>(null);
  const [mapping, setMapping] = useState<VehicleColumnMapping>({});
  const [unitId, setUnitId] = useState("");
  const [remember, setRemember] = useState(false);
  const [mappingNotice, setMappingNotice] = useState<"loaded" | "saved" | "failed" | null>(null);
  const [result, setResult] = useState<FleetImportResult | null>(null);
  const [error, setError] = useState("");
  const mapped = useMemo(() => {
    if (!sheet || !validVehicleMapping(sheet.headers, mapping)) return { rows: [], error: null };
    try { return { rows: mapVehicleCsv(sheet, mapping).map(row => ({ ...row, unitId: unitId || null })), error: null }; }
    catch (cause) { return { rows: [], error: cause as VehicleMappingError }; }
  }, [sheet, mapping, unitId]);
  const mutation = useMutation({
    mutationFn: (validateOnly: boolean) => fleetImport(mapped.rows, validateOnly),
    onSuccess: async data => {
      setResult(data);
      if (data.valid && remember && sheet)
        setMappingNotice(writeFleetPreference(preferenceKey, { headers: sheet.headers, mapping }) ? "saved" : "failed");
      if (data.imported) {
        await client.invalidateQueries({ queryKey: ["fleet", tenant] });
        toast.success(t("import.success", { count: data.count }));
        onClose();
      }
    },
  });
  const invalidate = () => { setResult(null); mutation.reset(); };
  const readFile = async (file?: File) => {
    setSheet(null); setMapping({}); setError(""); setMappingNotice(null); invalidate();
    if (!file) return;
    if (file.size > 1_048_576) { setError(t("import.limit")); return; }
    try {
      const parsed = readVehicleCsv(await file.text());
      const stored = restoreVehicleMapping(readFleetPreference(preferenceKey), parsed.headers);
      setSheet(parsed); setMapping(stored ?? inferVehicleMapping(parsed.headers));
      if (stored) { setMappingNotice("loaded"); setRemember(true); }
    } catch { setError(t("import.invalid")); }
  };
  const columnField = (field: string) => <Field key={field} id={`fleet-map-${field}`}
    label={t(fleetKey(`field.${field}`), { unit: "km" })} required={requiredVehicleImportFields.includes(field)}>
    <select id={`fleet-map-${field}`} className="fleet-input" value={mapping[field] ?? ""} disabled={mutation.isPending}
      onChange={event => { const next = { ...mapping }; if (event.target.value === "") delete next[field]; else next[field] = Number(event.target.value); setMapping(next); setMappingNotice(null); invalidate(); }}>
      <option value="">{t("import.unmapped")}</option>
      {sheet?.headers.map((header, index) => <option key={index} value={index}>{header}</option>)}
    </select>
  </Field>;
  return <Dialog open onOpenChange={open => { if (!open && !mutation.isPending) onClose(); }}>
    <DialogContent className="max-h-[calc(100dvh-2rem)] overflow-y-auto sm:max-w-3xl">
      <DialogHeader><DialogTitle>{t("import.title")}</DialogTitle><DialogDescription>{t("import.description")}</DialogDescription></DialogHeader>
      <div className="fleet-form-body space-y-5">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <p className="max-w-md text-xs text-[var(--color-muted-foreground)]">{t("import.limit")}</p>
          <Button variant="outline" size="sm" onClick={() => downloadFile(new Blob(["\uFEFF", vehicleCsvTemplate], { type: "text/csv;charset=utf-8" }), "fleet-vehicles-template.csv")}><Download className="size-4" />{t("import.template")}</Button>
        </div>
        <Field id="fleet-import-file" label={t("import.file")}><Input id="fleet-import-file" type="file" accept=".csv,text/csv" disabled={mutation.isPending} onChange={event => void readFile(event.target.files?.[0])} /></Field>
        {error && <FleetError error={error} />}
        {sheet && <>
          <fieldset className="space-y-3"><legend className="font-semibold">{t("import.mapTitle")}</legend>
            <p className="text-xs leading-relaxed text-[var(--color-muted-foreground)]">{t("import.mapHint", { count: sheet.rows.length })}</p>
            <div className="grid gap-4 sm:grid-cols-2">{requiredVehicleImportFields.map(columnField)}</div>
            <details className="rounded-lg border border-[var(--color-border)] p-3"><summary className="cursor-pointer text-sm">{t("import.optionalColumns")}</summary><div className="grid gap-4 pt-4 sm:grid-cols-2">{vehicleImportFields.filter(field => !requiredVehicleImportFields.includes(field)).map(columnField)}</div></details>
          </fieldset>
          <p className="text-xs text-[var(--color-muted-foreground)]">{t("import.canonicalUnits")}</p>
          <FleetFields fields={[{ name: "unitId", type: "organization" }]} scopePermission="Manage" values={{ unitId }} disabled={mutation.isPending}
            onChange={(_field, value) => { setUnitId(String(value)); invalidate(); }} />
          <p className="text-xs leading-relaxed text-[var(--color-muted-foreground)]">{t("import.unitHint")}</p>
          <label className="fleet-check"><input id="fleet-remember-mapping" type="checkbox" checked={remember} disabled={mutation.isPending} onChange={event => setRemember(event.target.checked)} /><span>{t("import.rememberMapping")}<span className="mt-1 block text-xs font-normal text-[var(--color-muted-foreground)]">{t("import.mappingScope")}</span></span></label>
          {mappingNotice && <p role="status" className="text-xs text-[var(--color-primary)]">{t(fleetKey(`import.mapping${mappingNotice[0].toUpperCase()}${mappingNotice.slice(1)}`))}</p>}
          {!validVehicleMapping(sheet.headers, mapping) && <p role="status" className="text-sm">{t("import.mappingRequired")}</p>}
        </>}
        {mapped.error && <FleetError error={t("import.rowValue", { row: mapped.error.row, field: t(fleetKey(`field.${mapped.error.field}`), { unit: "km" }) })} />}
        {mapped.rows.length > 0 && <section className="space-y-2"><h3 className="text-sm font-semibold">{t("import.preview")}</h3><div className="fleet-table-wrap"><table className="fleet-table"><thead><tr>{requiredVehicleImportFields.map(field => <th key={field} scope="col">{t(fleetKey(`field.${field}`))}</th>)}</tr></thead><tbody>{mapped.rows.slice(0, 10).map((row, index) => <tr key={index}>{requiredVehicleImportFields.map(field => <td key={field} data-label={t(fleetKey(`field.${field}`))}>{String((row as Record<string, unknown>)[field] ?? "")}</td>)}</tr>)}</tbody></table></div></section>}
        {mutation.isError && <FleetError error={mutation.error} />}
        {result?.valid && <p role="status" className="rounded-lg bg-[var(--color-primary-soft)] p-3 text-sm text-[var(--color-primary)]">{t("import.ready", { count: result.count })}</p>}
        {!!result?.errors.length && <ul role="alert" className="space-y-2 rounded-lg border border-[var(--color-destructive)] p-3 text-sm text-[var(--color-destructive)]">{result.errors.map((item, index) => <li key={index}>{t("import.row", { row: item.row })}: {item.message}</li>)}</ul>}
      </div>
      <DialogFooter><Button variant="outline" disabled={mutation.isPending} onClick={onClose}>{t("common.cancel")}</Button>
        <Button disabled={!mapped.rows.length || mutation.isPending} onClick={() => mutation.mutate(!result?.valid)}>{mutation.isPending ? <LoaderCircle className="size-4 animate-spin" /> : <FileUp className="size-4" />}{result?.valid ? t("import.confirm", { count: result.count }) : t("import.review")}</Button>
      </DialogFooter>
    </DialogContent>
  </Dialog>;
}
