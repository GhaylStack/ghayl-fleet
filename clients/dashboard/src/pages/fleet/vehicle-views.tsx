import { useEffect, useState, type FormEvent } from "react";
import { useTranslation } from "react-i18next";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { resourceSpecs } from "./model";
import { readFleetPreference, writeFleetPreference } from "./preferences";

export type VehicleViewFilters = { search: string; technicalStatus: string };
type VehicleView = VehicleViewFilters & { name: string };

const maxViews = 20;
const maxNameLength = 60;
const maxSearchLength = 200;
const statuses = resourceSpecs.vehicles.statuses ?? [];
const normalizeName = (name: string) => name.trim().normalize("NFC").toLowerCase();

function validFilters(filters: VehicleViewFilters) {
  return filters.search.trim().length <= maxSearchLength &&
    (!filters.technicalStatus || statuses.includes(filters.technicalStatus));
}

function readViews(preferenceKey: string): VehicleView[] {
  const value = readFleetPreference(preferenceKey);
  if (!Array.isArray(value)) return [];
  const seen = new Set<string>();
  const result: VehicleView[] = [];
  for (const row of value) {
    if (!row || typeof row !== "object") continue;
    const { name, search, technicalStatus } = row as Record<string, unknown>;
    if (typeof name !== "string" || typeof search !== "string" || typeof technicalStatus !== "string") continue;
    const compareName = normalizeName(name);
    if (!compareName || name.length > maxNameLength || seen.has(compareName) ||
      !validFilters({ search, technicalStatus })) continue;
    seen.add(compareName);
    result.push({ name, search, technicalStatus });
    if (result.length >= maxViews) break;
  }
  return result;
}

const en = {
  heading: "Saved vehicle views",
  select: "Saved view",
  choose: "Choose a view",
  name: "View name",
  save: "Save current filters",
  apply: "Apply view",
  remove: "Delete view",
  empty: "No saved views.",
  duplicate: "A view already uses this name.",
  limit: "You can save up to 20 views.",
  unavailable: "This browser could not save your views.",
  saved: "View saved.",
  applied: "View applied.",
  removed: "View deleted.",
};

const ar: typeof en = {
  heading: "عروض المركبات المحفوظة",
  select: "العرض المحفوظ",
  choose: "اختر عرضًا",
  name: "اسم العرض",
  save: "حفظ عوامل التصفية الحالية",
  apply: "تطبيق العرض",
  remove: "حذف العرض",
  empty: "لا توجد عروض محفوظة.",
  duplicate: "يوجد عرض بهذا الاسم.",
  limit: "يمكنك حفظ 20 عرضًا كحد أقصى.",
  unavailable: "تعذّر حفظ عروضك في هذا المتصفح.",
  saved: "تم حفظ العرض.",
  applied: "تم تطبيق العرض.",
  removed: "تم حذف العرض.",
};

export function VehicleViews({ preferenceKey, filters, ready, onApply }: {
  preferenceKey: string;
  filters: VehicleViewFilters;
  ready: boolean;
  onApply: (filters: VehicleViewFilters) => void;
}) {
  const { i18n } = useTranslation();
  const copy = i18n.language.startsWith("ar") ? ar : en;
  const [views, setViews] = useState(() => readViews(preferenceKey));
  const [name, setName] = useState("");
  const [selected, setSelected] = useState("");
  const [error, setError] = useState<"duplicate" | "limit" | "unavailable" | null>(null);
  const [notice, setNotice] = useState<"saved" | "applied" | "removed" | null>(null);
  const selectedView = views.find(view => normalizeName(view.name) === selected);
  const canSave = ready && name.trim() !== "" && validFilters(filters);

  useEffect(() => {
    const synced = (event: StorageEvent) => {
      if (event.key === preferenceKey || event.key === null) setViews(readViews(preferenceKey));
    };
    window.addEventListener("storage", synced);
    return () => window.removeEventListener("storage", synced);
  }, [preferenceKey]);

  function persist(next: VehicleView[]) {
    if (!writeFleetPreference(preferenceKey, next)) {
      setError("unavailable");
      return false;
    }
    setError(null);
    setViews(next);
    return true;
  }

  function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!canSave) return;
    const updated = readViews(preferenceKey);
    const compareName = normalizeName(name);
    setNotice(null);
    if (updated.some(view => normalizeName(view.name) === compareName)) {
      setError("duplicate");
      return;
    }
    if (updated.length >= maxViews) {
      setError("limit");
      return;
    }
    if (persist([...updated, { name: name.trim(), ...filters }])) {
      setName("");
      setSelected(compareName);
      setNotice("saved");
    }
  }

  function remove() {
    if (!selectedView) return;
    const updated = readViews(preferenceKey).filter(view => normalizeName(view.name) !== selected);
    setNotice(null);
    if (persist(updated)) {
      setSelected("");
      setNotice("removed");
    }
  }

  return (
    <details className="rounded-xl border px-4 py-2">
      <summary className="cursor-pointer rounded text-sm font-medium focus-visible:outline focus-visible:outline-offset-4">
        {copy.heading}
      </summary>
      <div className="mt-3 space-y-3">
        {views.length > 0 ? <div className="flex flex-wrap items-end gap-2">
          <label className="grid gap-1 text-sm">
            {copy.select}
            <select className="fleet-input" value={selectedView ? selected : ""}
              onChange={event => { setSelected(event.target.value); setNotice(null); setError(null); }}>
              <option value="">{copy.choose}</option>
              {views.map(view => <option key={normalizeName(view.name)} value={normalizeName(view.name)}>{view.name}</option>)}
            </select>
          </label>
          <Button type="button" size="sm" variant="outline" disabled={!selectedView} onClick={() => {
            if (!selectedView) return;
            onApply(selectedView);
            setError(null);
            setNotice("applied");
          }}>{copy.apply}</Button>
          <Button type="button" size="sm" variant="outline" disabled={!selectedView} onClick={remove}>{copy.remove}</Button>
        </div> : <p className="text-sm text-muted-foreground">{copy.empty}</p>}
        <form className="flex flex-wrap items-end gap-2" onSubmit={save}>
          <label className="grid gap-1 text-sm">
            {copy.name}
            <Input value={name} maxLength={maxNameLength}
              onChange={event => { setName(event.target.value); setNotice(null); setError(null); }} />
          </label>
          <Button type="submit" size="sm" variant="outline" disabled={!canSave}>{copy.save}</Button>
        </form>
        {notice && <p role="status" className="text-sm">{copy[notice]}</p>}
        {error && <p role="alert" className="text-sm">{copy[error]}</p>}
      </div>
    </details>
  );
}
