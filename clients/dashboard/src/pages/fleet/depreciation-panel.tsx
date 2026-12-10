import { useId, useState } from "react";
import { useTranslation } from "react-i18next";
import type { FleetCostSummary, VehicleTotalCost } from "@/api/fleet";
import { Field } from "@/components/list/field";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { depreciation, type Assumptions } from "./depreciation";
import { useFleetFormat } from "./hooks";

const copy = {
  title: ["Estimate vehicle depreciation", "تقدير إهلاك المركبة"],
  privacy: ["Estimates stay on this screen and are excluded from recorded totals and exports. Changing vehicle or report period, closing this section or leaving clears the assumptions.",
    "تبقى التقديرات في هذه الشاشة ولا تدخل في المصروفات المسجّلة أو التصدير. تُمسح الفرضيات عند تغيير المركبة أو الفترة أو إغلاق القسم أو مغادرة الصفحة."],
  choose: ["Choose a reported vehicle", "اختر مركبة من التقرير"],
  actual: ["Recorded cost for the period", "التكلفة المسجّلة للفترة"],
  method: ["Straight-line method v1 spreads initial value less residual value evenly over the assumed life, including both dates. The period estimate subtracts cumulative amounts rounded to 0.001. Acquisition or lease costs may already be recorded. Keep the figures separate.",
    "توزّع طريقة القسط الثابت (الإصدار 1) الفرق بين القيمة الأولية والمتبقية بالتساوي على أيام العمر المفترض، بما فيها يومَا البداية والنهاية. تقدير الفترة هو الفرق بين مبلغين تراكميين مقرّبين إلى 0.001. قد تكون تكلفة الشراء أو الإيجار مسجّلة بالفعل، لذا أبقِ المبلغين منفصلين."],
  basis: ["Initial value", "القيمة الأولية"],
  residual: ["Expected residual value", "القيمة المتبقية المتوقعة"],
  first: ["First day in service", "أول يوم في الخدمة"],
  last: ["Last day of assumed life", "آخر يوم من العمر المفترض"],
  amounts: ["Enter both values from zero to one billion with up to three decimal places. Residual value cannot exceed initial value.",
    "أدخل القيمتين من صفر إلى مليار بثلاث منازل عشرية على الأكثر. لا تتجاوز القيمة المتبقية القيمة الأولية."],
  dates: ["Enter valid dates in order. A single day is allowed.", "أدخل تاريخين صحيحين بالترتيب. يمكن اختيار اليوم نفسه."],
  calculate: ["Calculate estimate", "احسب التقدير"],
  clear: ["Clear assumptions", "مسح الفرضيات"],
  revision: ["Assumptions revision", "نسخة الفرضيات"],
  estimate: ["Estimated depreciation for the period", "الإهلاك التقديري للفترة"],
  days: ["Overlapping days / useful life in days", "أيام التداخل / أيام العمر المفترض"],
  outside: ["The service dates fall outside this report period.", "تقع أيام الخدمة خارج فترة التقرير."],
} as const;

function useCopy() {
  const { i18n } = useTranslation("fleet");
  return (key: keyof typeof copy) => copy[key][i18n.language.startsWith("ar") ? 1 : 0];
}

export function DepreciationPanel({ data }: { data: FleetCostSummary }) {
  const text = useCopy();
  const id = useId();
  const [open, setOpen] = useState(false);
  const [selected, select] = useState("");
  if (!data.vehicles.length) return null;
  const vehicle = data.vehicles.find(row => row.vehicleId === selected);
  return <details className="mt-5 min-w-0 rounded-lg border p-4 text-sm [overflow-wrap:anywhere]"
    onToggle={event => { setOpen(event.currentTarget.open); if (!event.currentTarget.open) select(""); }}>
    <summary className="cursor-pointer font-medium">{text("title")}</summary>
    {open && <div className="mt-4 grid min-w-0 gap-4">
      <p>{text("privacy")}</p>
      <Field id={id} label={text("choose")}>
        <select className="fleet-input w-full min-w-0" id={id} value={vehicle ? selected : ""}
          onChange={event => select(event.target.value)}>
          <option value="">—</option>
          {data.vehicles.map(row => <option key={row.vehicleId} value={row.vehicleId}>{row.code} · {row.registration}</option>)}
        </select>
      </Field>
      {vehicle && <Scenario key={selected} vehicle={vehicle} report={data} />}
    </div>}
  </details>;
}

type Estimate = Exclude<ReturnType<typeof depreciation>, string>;
const blank: Assumptions = { basis: "", residual: "", first: "", last: "" };

function Scenario({ vehicle, report }: { vehicle: VehicleTotalCost; report: FleetCostSummary }) {
  const text = useCopy();
  const { t } = useTranslation("fleet");
  const format = useFleetFormat();
  const id = useId();
  const [draft, setDraft] = useState(blank);
  const [history, setHistory] = useState<Estimate[]>([]);
  const [error, setError] = useState<"amounts" | "dates" | null>(null);
  const money = (value: number) => <bdi dir="ltr">{report.currency} {format.number(value, 3)}</bdi>;
  const dates = (first: string, last: string) => <bdi>{format.date(first)} – {format.date(last)}</bdi>;
  return <>
    <div className="space-y-1 rounded-lg border p-3">
      <p>{dates(report.from, report.to)}</p>
      <p>{text("actual")} · {money(vehicle.totalCost)}</p>
      <p>{t("metric.completedTrips")} · {format.number(vehicle.completedTrips, 0)}</p>
      <p>{vehicle.distanceKm > 0 ? format.distance(vehicle.distanceKm) : t("costs.noDistance")}</p>
    </div>
    <p>{text("method")}</p>
    <form autoComplete="off" className="grid min-w-0 gap-3 sm:grid-cols-2" onSubmit={event => {
      event.preventDefault();
      const result = depreciation(draft, report.from, report.to);
      if (typeof result === "string") { setError(result); return; }
      setError(null);
      setHistory(previous => [result, ...previous]);
    }}>
      {(["basis", "residual", "first", "last"] as const).map(name => {
        const amount = name === "basis" || name === "residual";
        return <Field key={name} id={id + name} required label={text(name) + (amount ? " (" + report.currency + ")" : "")}>
          <Input required id={id + name} type={amount ? "text" : "date"} dir="ltr" autoComplete="off"
            inputMode={amount ? "decimal" : undefined} maxLength={amount ? 14 : undefined}
            value={draft[name]} onChange={event => { setError(null); setDraft({ ...draft, [name]: event.target.value }); }} />
        </Field>;
      })}
      {error && <p role="alert" className="sm:col-span-2">{text(error)}</p>}
      <Button type="submit">{text("calculate")}</Button>
      <Button type="button" variant="outline" onClick={() => { setDraft(blank); setHistory([]); setError(null); }}>
        {text("clear")}
      </Button>
    </form>
    <div aria-live="polite" className="grid gap-3">
      {history.map((entry, index) => <article key={history.length - index} className="space-y-1 rounded-lg border p-3">
        <h4>{text("revision")} {history.length - index}</h4>
        <p className="font-semibold">{text("estimate")} · {money(entry.amount)}</p>
        <p>{text("basis")} · {money(entry.basis)} · {text("residual")} · {money(entry.residual)}</p>
        <p>{dates(entry.first, entry.last)}</p>
        <p>{text("days")} · <bdi dir="ltr">{entry.days} / {entry.life}</bdi></p>
        {entry.days === 0 && <p>{text("outside")}</p>}
      </article>)}
    </div>
  </>;
}
