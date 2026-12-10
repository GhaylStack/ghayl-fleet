import { useState, type FormEvent } from "react";
import { skipToken, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { fleetUnits, fleetWrite, type FleetPage } from "@/api/fleet";
import { apiFetch } from "@/lib/api-client";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { useFleet } from "./context";
import { useFleetFormat } from "./hooks";
import { FleetError, FleetLoading, FleetPager } from "./ui";

const priorities = ["low", "normal", "high", "critical"] as const;
type Priority = (typeof priorities)[number];

type Definition = {
  name: string;
  intervalDays: number | null;
  intervalKm: number | null;
  intervalEngineHours: number | null;
  priority: Priority;
  blocksOperation: boolean;
};
type TemplateVersion = { templateId: string; version: number; definition: Definition; createdOnUtc: string };
type Template = { id: string; unitId: string | null; revision: number; currentVersion: TemplateVersion };

const endpoint = "service-templates";
const defaults: Definition = {
  name: "", intervalDays: null, intervalKm: null, intervalEngineHours: null, priority: "normal", blocksOperation: false,
};
const text = {
  en: {
    title: "Service template library", empty: "There are no templates in the current scope.",
    add: "New template", name: "Template name", days: "Repeat every (days)", distance: "Repeat every (km)",
    hours: "Repeat every (engine hours)", priority: "Priority", blocking: "Block vehicle operation when due",
    unit: "Owning unit", shared: "Workspace-wide", create: "Create template", publish: "Publish new version",
    history: "Version history", noIntervals: "Enter at least one recurrence interval.",
    revisions: "Revision", version: "Version", published: "Published", refresh: "Review current record",
    priorityLabels: { low: "Low", normal: "Normal", high: "High", critical: "Critical" },
  },
  ar: {
    title: "مكتبة قوالب الصيانة", empty: "لا توجد قوالب ضمن نطاق الوصول الحالي.",
    add: "قالب جديد", name: "اسم القالب", days: "التكرار كل (يوم)", distance: "التكرار كل (كم)",
    hours: "التكرار كل (ساعة تشغيل)", priority: "الأولوية", blocking: "إيقاف تشغيل المركبة عند الاستحقاق",
    unit: "الوحدة المالكة", shared: "مساحة العمل", create: "إنشاء القالب", publish: "نشر إصدار جديد",
    history: "سجل الإصدارات", noIntervals: "أدخل فترة تكرار واحدة على الأقل.",
    revisions: "المراجعة", version: "الإصدار", published: "تاريخ النشر", refresh: "مراجعة السجل الحالي",
    priorityLabels: { low: "منخفضة", normal: "عادية", high: "عالية", critical: "حرجة" },
  },
};
const paging = (page: number) => new URLSearchParams({ page: String(page), pageSize: "20" });
const templatePath = (id: string) => `${endpoint}/${encodeURIComponent(id)}`;

export function ServiceTemplateLibrary() {
  const { i18n } = useTranslation();
  const copy = text[i18n.language.startsWith("ar") ? "ar" : "en"];
  const [expanded, setExpanded] = useState(false);
  return (
    <section className="space-y-3 rounded-xl border p-4">
      <Button type="button" variant="outline" size="sm" aria-expanded={expanded}
        aria-controls={expanded ? "service-template-library" : undefined}
        onClick={() => setExpanded(current => !current)}>
        {copy.title}
      </Button>
      {expanded && <TemplateLibrary copy={copy} />}
    </section>
  );
}

type Copy = typeof text.en;

function TemplateLibrary({ copy }: { copy: Copy }) {
  const { tenant, can } = useFleet();
  const [page, setPage] = useState(1);
  const [selected, setSelected] = useState<Template | "new" | null>(null);
  const templates = useQuery({
    queryKey: ["fleet", tenant, endpoint, page],
    queryFn: () => apiFetch<FleetPage<Template>>(`/api/v1/fleet/${endpoint}?${paging(page)}`),
  });
  return (
    <div id="service-template-library" className="space-y-3">
      {can("Maintain") && <Button type="button" size="sm" onClick={() => setSelected("new")}>{copy.add}</Button>}
      {templates.isPending && <FleetLoading />}
      {templates.isError && <FleetError error={templates.error} retry={() => void templates.refetch()} />}
      {templates.data?.items.length === 0 && <p>{copy.empty}</p>}
      <ul className="space-y-2">
        {templates.data?.items.map(template => (
          <li key={template.id} className="flex flex-wrap items-center gap-3 rounded-lg border p-3">
            <button type="button" className="font-medium underline underline-offset-4"
              onClick={() => setSelected(template)}>{template.currentVersion.definition.name}</button>
            <span className="text-sm text-muted-foreground">{copy.version} {template.currentVersion.version}</span>
          </li>
        ))}
      </ul>
      {templates.data && <FleetPager page={page} pageSize={templates.data.pageSize} total={templates.data.totalCount} onPage={setPage} />}
      {selected && (
        <TemplateDetail key={selected === "new" ? "new" : `${selected.id}:${selected.revision}`}
          selected={selected} copy={copy} canMaintain={can("Maintain")} onSaved={setSelected} />
      )}
    </div>
  );
}

function TemplateDetail({ selected, copy, onSaved, canMaintain }: {
  selected: Template | "new";
  copy: Copy;
  onSaved: (value: Template) => void;
  canMaintain: boolean;
}) {
  const { tenant } = useFleet();
  const { i18n } = useTranslation();
  const format = useFleetFormat();
  const client = useQueryClient();
  const current = selected === "new" ? null : selected;
  const [definition, setDefinition] = useState(current?.currentVersion.definition ?? defaults);
  const [unit, setUnit] = useState("");
  const [page, setPage] = useState(1);
  const [intervalError, setIntervalError] = useState(false);
  const history = useQuery({
    queryKey: ["fleet", tenant, endpoint, current?.id, "versions", page],
    queryFn: current === null ? skipToken : () =>
      apiFetch<FleetPage<TemplateVersion>>(`/api/v1/fleet/${templatePath(current.id)}/versions?${paging(page)}`),
  });
  const units = useQuery({
    enabled: !current && canMaintain,
    queryKey: ["fleet", tenant, "units", "Maintain"],
    queryFn: () => fleetUnits("Maintain"),
  });
  const save = useMutation({
    mutationFn: () => current
      ? fleetWrite<Template>(`${templatePath(current.id)}/versions`, { revision: current.revision, definition })
      : fleetWrite<Template>(endpoint, { unitId: unit || null, definition }),
    onSuccess: async (saved) => {
      await client.invalidateQueries({ queryKey: ["fleet", tenant, endpoint] });
      onSaved(saved);
    },
  });
  const reviewCurrent = useMutation({
    mutationFn: (template: Template) => apiFetch<Template>(`/api/v1/fleet/${templatePath(template.id)}`),
    onSuccess: onSaved,
  });
  const submit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (save.isPending) return;
    const missing = definition.intervalDays === null && definition.intervalKm === null && definition.intervalEngineHours === null;
    setIntervalError(missing);
    if (!missing) save.mutate();
  };
  const intervalField = (field: "intervalDays" | "intervalKm" | "intervalEngineHours", label: string) => (
    <label className="grid gap-1.5 text-sm">
      {label}
      <Input type="number" min={field === "intervalDays" ? 1 : 0.001}
        step={field === "intervalDays" ? 1 : 0.001} value={definition[field] ?? ""}
        onChange={event => setDefinition(previous => ({ ...previous, [field]: event.target.value === "" ? null : Number(event.target.value) }))} />
    </label>
  );

  return (
    <div className="space-y-4 rounded-lg border p-4">
      {canMaintain && (
        <form onSubmit={submit} className="space-y-3">
          {current && <p className="text-sm">{copy.revisions} {current.revision}</p>}
          {!current && <label className="grid gap-1.5 text-sm">
            {copy.unit}
            <select className="h-9 rounded-md border bg-background px-2" value={unit}
              onChange={event => setUnit(event.target.value)}>
              <option value="">{copy.shared}</option>
              {units.data?.map(owner => <option key={owner.id} value={owner.id}>
                {i18n.language.startsWith("ar") ? owner.arabicName || owner.name : owner.name}
              </option>)}
            </select>
          </label>}
          {units.isError && <FleetError error={units.error} retry={() => void units.refetch()} />}
          <label className="grid gap-1.5 text-sm">{copy.name}
            <Input required maxLength={200} value={definition.name}
              onChange={event => setDefinition(previous => ({ ...previous, name: event.target.value }))} />
          </label>
          <div className="grid gap-3 md:grid-cols-3">
            {intervalField("intervalDays", copy.days)}
            {intervalField("intervalKm", copy.distance)}
            {intervalField("intervalEngineHours", copy.hours)}
          </div>
          <label className="grid gap-1.5 text-sm">
            {copy.priority}
            <select className="h-9 rounded-md border bg-background px-2" value={definition.priority}
              onChange={event => {
                const priority = priorities.find(item => item === event.target.value);
                if (priority) setDefinition(previous => ({ ...previous, priority }));
              }}>
              {priorities.map(priority => <option key={priority} value={priority}>{copy.priorityLabels[priority]}</option>)}
            </select>
          </label>
          <label className="flex items-center gap-2 text-sm">
            <input type="checkbox" checked={definition.blocksOperation}
              onChange={event => setDefinition(previous => ({ ...previous, blocksOperation: event.target.checked }))} />
            {copy.blocking}
          </label>
          {intervalError && <p role="alert" className="text-sm text-destructive">{copy.noIntervals}</p>}
          <Button type="submit" disabled={save.isPending}>{current ? copy.publish : copy.create}</Button>
          {save.isError && <FleetError error={save.error} />}
          {save.isError && current && <Button type="button" variant="outline" disabled={reviewCurrent.isPending}
            onClick={() => reviewCurrent.mutate(current)}>{copy.refresh}</Button>}
          {reviewCurrent.isError && <FleetError error={reviewCurrent.error} />}
        </form>
      )}
      {current && <section aria-label={copy.history} className="space-y-2">
        <h3 className="font-medium">{copy.history}</h3>
        {history.isPending && <FleetLoading />}
        {history.isError && <FleetError error={history.error} retry={() => void history.refetch()} />}
        <ul className="space-y-2">
          {history.data?.items.map(version => <li key={version.version} className="space-y-1 rounded-lg border p-3">
            <p className="font-medium">{version.definition.name}</p>
            <p className="text-sm">{copy.version} {version.version} · {copy.published} {format.date(version.createdOnUtc)}</p>
            <dl className="grid gap-1 text-sm sm:grid-cols-3">
              <div><dt>{copy.days}</dt><dd>{version.definition.intervalDays ?? "—"}</dd></div>
              <div><dt>{copy.distance}</dt><dd>{version.definition.intervalKm ?? "—"}</dd></div>
              <div><dt>{copy.hours}</dt><dd>{version.definition.intervalEngineHours ?? "—"}</dd></div>
            </dl>
          </li>)}
        </ul>
        {history.data && <FleetPager page={page} pageSize={history.data.pageSize} total={history.data.totalCount} onPage={setPage} />}
      </section>}
    </div>
  );
}
