import { useId, useRef, useState } from "react";
import { useMutation } from "@tanstack/react-query";
import { fleetWrite } from "@/api/fleet";
import { decodeJwt } from "@/auth/jwt";
import { tokenStore } from "@/auth/token-store";
import { useAuth } from "@/auth/use-auth";
import { Button } from "@/components/ui/button";
import { ApiRequestError } from "@/lib/api-client";
import { chargingCsvMaxBytes, chargingCsvRows, chargingCsvTemplate } from "./charging-csv";
import { useChargingCopy } from "./charging-copy";
import { useFleet } from "./context";
import { downloadFile } from "./csv";
import { FleetFields } from "./ui";

type Counts = { rows: number; newCount: number; existingCount: number };

export function ChargingImport({ onSaved, onClose }: { onSaved: () => void; onClose: () => void }) {
  const t = useChargingCopy();
  const { tenant, settings, can } = useFleet();
  const { user, impersonation } = useAuth();
  const id = useId();
  const input = useRef<HTMLInputElement>(null);
  const [vehicleId, setVehicleId] = useState("");
  const [file, setFile] = useState<File | null>(null);
  const [rows, setRows] = useState<ReturnType<typeof chargingCsvRows> | null>(null);
  const [result, setResult] = useState<{ counts: Counts; confirmed: boolean } | null>(null);
  const [inputError, setInputError] = useState(false);
  function requireSession() {
    const claims = decodeJwt(tokenStore.getAccessToken());
    if (!claims || tokenStore.getTenant() !== tenant || claims.tenant !== tenant || claims.sub !== user?.id ||
        (claims.act_sub ?? null) !== (impersonation?.actorUserId ?? null))
      throw new ApiRequestError(403, "Charging import session changed");
  }
  const preview = useMutation({
    mutationFn: async () => {
      if (!file || file.size > chargingCsvMaxBytes) throw new Error("Invalid charging CSV file");
      const text = new TextDecoder("utf-8", { fatal: true }).decode(await file.arrayBuffer());
      const parsed = chargingCsvRows(text, vehicleId, settings.currency);
      requireSession();
      const counts = await fleetWrite<Counts>("charging-events/import/validate", { rows: parsed });
      return { counts, parsed };
    },
    onSuccess: ({ counts, parsed }): void => {
      setRows(parsed);
      setResult({ counts, confirmed: false });
      preview.reset();
    },
    onError: error => setInputError(!(error instanceof ApiRequestError)),
    networkMode: "always", retry: false, gcTime: 0,
  });
  const confirm = useMutation({
    mutationFn: (parsed: NonNullable<typeof rows>) => {
      requireSession();
      return fleetWrite<Counts>("charging-events/import", { rows: parsed });
    },
    onSuccess: (counts): void => {
      setRows(null);
      setFile(null);
      if (input.current) input.current.value = "";
      setResult({ counts, confirmed: true });
      confirm.reset();
      onSaved();
    },
    networkMode: "always", retry: false, gcTime: 0,
  });
  const status = confirm.error instanceof ApiRequestError ? confirm.error.status : undefined;
  const uncertain = confirm.isError && (!status || status === 408 || status >= 500);
  const busy = preview.isPending || confirm.isPending;
  const locked = busy || uncertain;
  const reset = () => {
    setInputError(false);
    setResult(null);
    setRows(null);
    preview.reset();
    confirm.reset();
  };
  const startPreview = () => {
    if (!file || !vehicleId || !can("Manage") || locked) return;
    reset();
    preview.mutate();
  };
  const save = () => {
    if (rows && can("Manage") && !busy) confirm.mutate(rows);
  };

  return <div className="grid min-w-0 gap-4">
    <p>{t("importHint")}</p>
    <p>{t("private")}</p>
    <fieldset disabled={locked} className="grid min-w-0 gap-4">
      <FleetFields fields={[{ name: "vehicleId", type: "vehicle", required: true }]}
        values={{ vehicleId }} scopePermission="Manage" disabled={locked}
        onChange={(_, value) => { reset(); setVehicleId(String(value)); }} />
      <label htmlFor={id}>{t("importFile")}</label>
      <input id={id} ref={input} className="fleet-input"
        type="file" accept="text/csv,.csv" onChange={event => { reset(); setFile(event.target.files?.[0] ?? null); }} />
      <div><Button variant="outline" onClick={() => downloadFile(
        new Blob([chargingCsvTemplate], { type: "text/csv;charset=utf-8" }), "charging-sessions.csv")}>{t("importTemplate")}</Button></div>
    </fieldset>
    {busy && <p role="status">{t("importBusy")}</p>}
    {result && <div role="status" className="rounded-lg border p-4">
      <p>{t(result.confirmed ? "importComplete" : "importReady")}</p>
      <dl className="grid gap-2 sm:grid-cols-3">
        <div><dt>{t("importRows")}</dt><dd>{result.counts.rows}</dd></div>
        <div><dt>{t("importNew")}</dt><dd>{result.counts.newCount}</dd></div>
        <div><dt>{t("importExisting")}</dt><dd>{result.counts.existingCount}</dd></div>
      </dl>
    </div>}
    {(preview.isError || confirm.isError) && <p role="alert">{t(uncertain ? "importUncertain" : inputError ? "importInvalid" : "importDenied")}</p>}
    <div className="flex flex-wrap gap-3">
      <Button variant="outline" disabled={!vehicleId || !file || locked} onClick={startPreview}>{t("importValidate")}</Button>
      {rows && <Button disabled={busy || (confirm.isError && !uncertain)} onClick={save}>
        {t(uncertain ? "retry" : "importConfirm")}
      </Button>}
      <Button variant="outline" disabled={busy} onClick={onClose}>{t("back")}</Button>
    </div>
  </div>;
}
