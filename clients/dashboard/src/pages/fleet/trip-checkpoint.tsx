import { useCallback, useEffect, useRef, useState } from "react";
import { MapPin, NotebookPen } from "lucide-react";
import { useTranslation } from "react-i18next";
import type { FleetRecord } from "@/api/fleet";
import { Button } from "@/components/ui/button";
import { readDraft, writeDraft } from "@/lib/trip-drafts";
import { useFleet } from "./context";
import { useFleetFormat } from "./hooks";
import { fleetKey, fromCanonical } from "./model";
import { useCheckpointCopy } from "./trip-checkpoint-copy";

type Fix = { coordinates: string; accuracy: number; captured: string };
type LocationState = "idle" | "locating" | "unavailable" | "denied" | Fix;

function LocationCheck({ current }: { current: () => boolean }) {
  const t = useCheckpointCopy();
  const [location, setLocation] = useState<LocationState>("idle");
  const [copy, setCopy] = useState<"copied" | "failed" | null>(null);
  const request = useRef(0);
  const invalidate = useCallback(() => { request.current++; }, []);
  const clear = useCallback(() => {
    invalidate();
    setLocation("idle");
    setCopy(null);
  }, [invalidate]);
  useEffect(() => {
    const hide = () => { if (document.hidden) clear(); };
    document.addEventListener("visibilitychange", hide);
    window.addEventListener("pagehide", clear);
    return () => {
      invalidate();
      document.removeEventListener("visibilitychange", hide);
      window.removeEventListener("pagehide", clear);
    };
  }, [clear, invalidate]);
  function locate() {
    if (!current()) return;
    clear();
    if (!window.isSecureContext || !navigator.geolocation) return setLocation("unavailable");
    const id = request.current;
    const live = () => request.current === id && current() && !document.hidden;
    setLocation("locating");
    try {
      navigator.geolocation.getCurrentPosition(({ coords, timestamp }) => {
        if (!live()) return;
        const { latitude, longitude, accuracy } = coords;
        if (![latitude, longitude, accuracy, timestamp].every(Number.isFinite) ||
          Math.abs(latitude) > 90 || Math.abs(longitude) > 180 || accuracy < 0 ||
          Math.abs(Date.now() - timestamp) > 60_000) return setLocation("unavailable");
        setLocation({
          coordinates: latitude.toFixed(6) + ", " + longitude.toFixed(6),
          accuracy: Math.ceil(accuracy),
          captured: new Date(timestamp).toISOString(),
        });
      }, (error) => {
        if (live()) setLocation(error.code === 1 ? "denied" : "unavailable");
      }, { maximumAge: 0, timeout: 15000, enableHighAccuracy: true });
    } catch { setLocation("unavailable"); }
  }
  async function copyFix(fix: Fix) {
    if (!current() || document.hidden) return;
    const id = request.current;
    try {
      await navigator.clipboard.writeText(fix.coordinates + " ±" + fix.accuracy + " m · " + fix.captured);
      if (id === request.current) setCopy("copied");
    } catch { if (id === request.current) setCopy("failed"); }
  }
  return (
    <div className="space-y-2 border-t border-[var(--color-border)] pt-3">
      <p className="text-xs text-[var(--color-muted-foreground)]">{t("privacy")}</p>
      {typeof location === "object" ? (
        <div className="space-y-1" aria-live="polite">
          <bdi dir="ltr" className="select-all font-mono">{location.coordinates}</bdi>
          <p>{t("accuracy")} · <bdi>{location.accuracy}</bdi></p>
          <time dir="ltr" dateTime={location.captured}>{location.captured}</time>
          {copy && <p>{t(copy)}</p>}
        </div>
      ) : location !== "idle" && <p role="status">{t(location)}</p>}
      <div className="flex flex-wrap gap-2">
        {typeof location === "object" ? (
          <Button type="button" variant="outline" onClick={() => void copyFix(location)}>{t("copy")}</Button>
        ) : location !== "locating" && (
          <Button type="button" variant="outline" onClick={locate}><MapPin aria-hidden className="size-4" />{t("locate")}</Button>
        )}
        {location !== "idle" && <Button type="button" variant="ghost" onClick={clear}>{t("clear")}</Button>}
      </div>
    </div>
  );
}

export function TripCheckpoint({ draftKey, record, reading, onUse, current, connected, pending }: {
  draftKey: string;
  record: FleetRecord;
  reading: unknown;
  onUse: (value: number) => void;
  current: () => boolean;
  connected: boolean;
  pending: boolean;
}) {
  const { settings } = useFleet();
  const format = useFleetFormat();
  const { t: translate } = useTranslation("fleet");
  const t = useCheckpointCopy();
  const [draft, setDraft] = useState(() => readDraft(draftKey));
  const [reviewed, setReviewed] = useState(false);
  const value = Number(reading);
  const valid = reading != null && reading !== "" && Number.isFinite(value) && value >= 0;
  const unit = settings.distanceUnit;
  const distance = (amount: number) => format.number(amount, 3) + " " + translate(fleetKey("unit." + unit));
  const delta = typeof record.startOdometerKm === "number" && valid
    ? value - fromCanonical(record.startOdometerKm, "odometerKm", settings) : null;
  const applicable = draft && typeof draft === "object" && draft.revision === record.revision &&
    draft.unit === unit && draft.vehicle === record.vehicleId ? draft : null;
  function save(discard: boolean) {
    if (!current() || (!discard && !valid)) return;
    const next = discard ? null : {
      revision: Number(record.revision), vehicle: String(record.vehicleId), unit, value, saved: Date.now(),
    };
    setDraft(writeDraft(draftKey, next) ? next : "blocked");
    setReviewed(false);
  }
  function useReading() {
    if (!current() || !applicable) return;
    const latest = readDraft(draftKey);
    if (!latest || typeof latest !== "object" || latest.saved !== applicable.saved ||
        latest.value !== applicable.value || latest.vehicle !== record.vehicleId ||
        latest.unit !== unit || latest.revision !== record.revision) {
      setDraft(latest);
      return;
    }
    onUse(latest.value);
    setReviewed(true);
  }
  return (
    <fieldset disabled={pending} className="min-w-0 space-y-3 rounded-xl border border-[var(--color-border)] p-3 text-sm [overflow-wrap:anywhere]">
      <legend className="px-1 font-semibold">{t("field")}</legend>
      {!connected && <p role="status" className="font-medium">{t("offline")}</p>}
      {delta != null && <p>{delta < -0.0005 ? t("lower") : <>{t("distance")} · <bdi>{distance(Math.max(0, delta))}</bdi></>}</p>}
      <p className="text-xs text-[var(--color-muted-foreground)]">{t("scope")}</p>
      {draft && (
        <div aria-live="polite" className="rounded-lg bg-[var(--color-primary-soft)] p-3">
          {applicable ? (
            <>
              <p>{t("stored")} · <bdi>{distance(applicable.value)}</bdi></p>
              <p>{format.date(new Date(applicable.saved).toISOString(), true)} · <bdi>{settings.timeZone}</bdi></p>
              {reviewed && <p>{t("check")}</p>}
            </>
          ) : <p>{t(draft === "blocked" ? "blocked" : "stale")}</p>}
        </div>
      )}
      <div className="flex flex-wrap gap-2">
        {applicable && <Button type="button" variant="outline" onClick={useReading}>{t("restore")}</Button>}
        {(!draft || applicable) && (
          <Button type="button" variant="outline" disabled={!valid} onClick={() => save(false)}>
            <NotebookPen aria-hidden className="size-4" />{t(applicable ? "replace" : "save")}
          </Button>
        )}
        {draft && <Button type="button" variant="ghost" onClick={() => save(true)}>{t("discard")}</Button>}
      </div>
      <LocationCheck current={current} />
    </fieldset>
  );
}
