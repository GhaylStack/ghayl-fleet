import { useEffect, useState, type FormEvent } from "react";
import { useMutation } from "@tanstack/react-query";
import { fleetWrite } from "@/api/fleet";
import { Button } from "@/components/ui/button";
import { ApiRequestError } from "@/lib/api-client";
import { useFleet } from "./context";
import { FleetError, FleetFields, SavingButton, VehicleLink } from "./ui";
import { useChargingCopy } from "./charging-copy";
import { chargingDraft, chargingRequest, deviceTime, type ChargingEvent } from "./charging-model";

export function ChargingEditor({ original, onSaved, onCancel }: {
  original?: ChargingEvent;
  onSaved: (event: ChargingEvent) => void;
  onCancel: () => void;
}) {
  const t = useChargingCopy();
  const { settings, can } = useFleet();
  const [draft, setDraft] = useState(() => chargingDraft(original));
  // Keep both the revision snapshot and the transaction identity stable for
  // this editor. Never replace either from a background query refresh.
  const [transactionId] = useState(() => original?.transactionId ?? crypto.randomUUID());
  const [currency] = useState(original?.currency ?? settings.currency);
  const [submitted, setSubmitted] = useState(false);
  const payload = chargingRequest(draft, currency, transactionId, original?.revision);
  const save = useMutation({
    mutationFn: (body: object) => original
      ? fleetWrite<ChargingEvent>("charging-events/" + encodeURIComponent(original.id), body, "PUT")
      : fleetWrite<ChargingEvent>("charging-events", body),
    // Do not queue financial writes for a later network or identity context.
    networkMode: "always",
    gcTime: 0,
    retry: false,
    onSuccess: onSaved,
  });
  const status = save.error instanceof ApiRequestError ? save.error.status : undefined;
  const uncertain = save.isError && (!status || status >= 500 || status === 408);
  const locked = save.isPending || uncertain;
  useEffect(() => {
    if (!locked) return;
    const warn = (event: BeforeUnloadEvent) => {
      event.preventDefault();
      event.returnValue = true;
    };
    window.addEventListener("beforeunload", warn);
    return () => window.removeEventListener("beforeunload", warn);
  }, [locked]);
  const update = (key: keyof typeof draft, value: string) => {
    setDraft(previous => ({ ...previous, [key]: value }));
    save.reset();
  };
  function submit(event: FormEvent) {
    event.preventDefault();
    setSubmitted(true);
    if (!can("Manage") || save.isPending || typeof payload === "string") return;
    save.mutate(payload);
  }

  return <form className="grid min-w-0 gap-5" onSubmit={submit} autoComplete="off">
    <fieldset disabled={locked} className="grid min-w-0 gap-4">
      {original ? <p><VehicleLink id={original.vehicleId} /> · {t("revision")} {original.revision}</p> : <>
        <p>{t("eligible")}</p>
        <FleetFields fields={[{ name: "vehicleId", type: "vehicle", required: true }]}
          values={{ vehicleId: draft.vehicleId }} disabled={locked} scopePermission="Manage"
          onChange={(_, value) => update("vehicleId", String(value))} />
      </>}
      <p id="charging-time-hint">{t("timeHint")} {t("example")} <bdi dir="ltr">2026-01-20 14:30+04:00</bdi></p>
      <div className="grid min-w-0 gap-4 md:grid-cols-2">
        {(["start", "end"] as const).map(key => <div className="min-w-0 space-y-2" key={key}>
          <label htmlFor={"charging-" + key}>{t(key)}</label>
          <input className="fleet-input" dir="ltr" required id={"charging-" + key}
            aria-describedby="charging-time-hint" value={draft[key]} onChange={e => update(key, e.target.value)} />
          <Button type="button" variant="outline" size="sm" aria-label={t("now") + " · " + t(key)}
            onClick={() => update(key, deviceTime(new Date()))}>{t("now")}</Button>
        </div>)}
      </div>
      <p id="charging-amount-hint">{t("amountHint")}</p>
      <div className="grid min-w-0 gap-4 sm:grid-cols-2">
        <label>{t("energy")}<input className="fleet-input" dir="ltr" inputMode="decimal" required
          aria-describedby="charging-amount-hint" value={draft.energy} onChange={e => update("energy", e.target.value)} /></label>
        <label>{t("cost")} <bdi>{currency}</bdi><input className="fleet-input" dir="ltr" inputMode="decimal" required
          aria-describedby="charging-amount-hint" value={draft.cost} onChange={e => update("cost", e.target.value)} /></label>
      </div>
      <p id="charging-privacy">{t("private")}</p>
      <label>{t("location")}<input className="fleet-input" dir="auto" maxLength={200} aria-describedby="charging-privacy"
        value={draft.location} onChange={e => update("location", e.target.value)} /></label>
      {original && <label>{t("reason")}<textarea className="fleet-input" dir="auto" required maxLength={500}
        aria-describedby="charging-privacy" value={draft.reason} onChange={e => update("reason", e.target.value)} /></label>}
    </fieldset>
    {submitted && typeof payload === "string" && <FleetError error={t(payload)} />}
    {save.isError && <FleetError error={uncertain ? t("uncertain") : status === 409
      ? t(original ? "conflict" : "createConflict") : status === 400 ? t("invalid") : save.error} />}
    {save.isPending && <p role="status">{t("pending")}</p>}
    <div className="flex flex-wrap gap-3">
      {uncertain ? <Button type="submit">{t("retry")}</Button> : <SavingButton pending={save.isPending} />}
      <Button type="button" variant="outline" disabled={save.isPending} onClick={onCancel}>
        {original && save.isError ? t("refresh") : t("cancel")}
      </Button>
    </div>
  </form>;
}
