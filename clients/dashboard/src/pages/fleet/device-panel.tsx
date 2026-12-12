import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";
import { Activity, MapPin } from "lucide-react";
import { apiFetch } from "@/lib/api-client";
import { Button } from "@/components/ui/button";
import { useFleet } from "./context";
import { FleetSection } from "./ui";

interface DeviceReport {
  status: "connected" | "disabled" | "available";
  origin?: string;
  id?: string;
  revision?: number;
  untilUtc?: string;
  location?: string;
  positions?: { latitude: number; longitude: number; eventTimeUtc: string; providerReceivedUtc: string; observedOnUtc: string }[];
  ingestion?: string;
  latest?: { capture?: {
    eventTimeUtc: string; providerReceivedUtc: string; expiresUtc: string;
    readings: { pid: string; status: string; value?: number; unit?: string }[];
    troubleCodes: { code: string }[]; troubleCodeStatus: string;
  }};
  driverId?: string;
  speed?: { summary?: { thresholdKmh: number; reportedCount: number; highestObservedKmh?: number;
    missingCount: number; unsupportedCount: number; invalidCount: number; aboveThresholdCount?: number;
    fromInclusiveUtc: string; untilExclusiveUtc: string } };
}

export function DevicePanel({ vehicleId }: { vehicleId: string }) {
  const { i18n } = useTranslation("fleet");
  const { can } = useFleet();
  const ar = i18n.language.startsWith("ar");
  const l = (en: string, arabic: string) => ar ? arabic : en;
  const [report, setReport] = useState<DeviceReport>();
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState(false);
  const [minutes, setMinutes] = useState("60");
  const [threshold, setThreshold] = useState("100");
  const [confirm, setConfirm] = useState(false);
  const capture = report?.latest?.capture;
  const speed = report?.speed?.summary;
  const position = report?.positions?.at(-1);
  const date = (s: string) => new Date(s).toLocaleString(i18n.language, { timeZone: "UTC" }) + " UTC";
  useEffect(() => {
    if (!report) return;
    const timer = window.setTimeout(() => setReport(undefined), 60000);
    return () => window.clearTimeout(timer);
  }, [report]);
  if (!can("Settings") || !can("Manage")) return null;

  async function run(op: "status" | "connect" | "disconnect" | "refresh") {
    setBusy(true);
    setFailed(false);
    setConfirm(false);
    const query = new URLSearchParams({ minutes, threshold });
    if (report?.id) {
      query.set("bindingId", report.id);
      query.set("revision", String(report.revision));
    }
    try {
      setReport(await apiFetch<DeviceReport>("/api/v1/fleet/devices/" + encodeURIComponent(vehicleId) +
        "/" + op + "?" + query, { method: "POST", cache: "no-store" }));
    } catch {
      setReport(undefined);
      setFailed(true);
    } finally { setBusy(false); }
  }

  const noData = l("No authorized readings for this period.", "لا توجد قراءات مصرّح بها لهذه الفترة.");
  const valid = /^\d+$/.test(threshold) && Number(threshold) <= 255;
  return <FleetSection title={l("Tracking & diagnostics", "التتبع والتشخيص")}>
    <div className="space-y-3 text-sm" aria-busy={busy}>
      <p>{l("Optional, read-only. Requires an operator-approved device and current consent.", "اختياري وللقراءة فقط. يتطلب جهازًا معتمدًا وموافقة سارية.")}</p>
      <div role="status">
        {busy && l("Checking…", "جارٍ التحقق…")}
        {failed && l("Access or device state changed. Check the link again.", "تغيّر الوصول أو حالة الجهاز. أعد فحص الربط.")}
        {report?.status === "disabled" && l("No current policy for this vehicle. Ask your operator to configure the device.", "لا توجد سياسة سارية للمركبة. اطلب من مسؤول التشغيل إعداد الجهاز.")}
        {report?.origin && <strong>{report.origin === "synthetic" ? l("Simulated data", "بيانات محاكاة") : l("Device data", "بيانات الجهاز")}</strong>}
      </div>
      {(!report || report.status === "disabled") && <Button disabled={busy} variant="outline" onClick={() => run("status")}>{l("Check device link", "فحص ارتباط الجهاز")}</Button>}
      {report?.status === "available" && <Button disabled={busy} onClick={() => run("connect")}>{l("Link approved device", "ربط الجهاز المعتمد")}</Button>}
      {report?.status === "connected" && <>
        <p className="break-all">{l("Mapping and revision", "مرجع الربط وإصداره")} · <bdi>{report.id} / {report.revision}</bdi></p>
        <p>{l("Linked until", "مرتبط حتى")} {date(report.untilUtc!)}</p>
        <div className="flex flex-wrap items-end gap-3">
          <label>{l("Look back", "الفترة السابقة")}<select className="fleet-input" value={minutes} disabled={busy} onChange={e => setMinutes(e.target.value)}>
            {[15,60,360,1440].map(m => <option key={m} value={m}>{m} {l("min","دقيقة")}</option>)}
          </select></label>
          <label>{l("Comparison speed (km/h)", "سرعة المقارنة (كم/س)")}<input className="fleet-input" type="number" max="255" min="0" value={threshold} aria-invalid={!valid} disabled={busy} onChange={e => setThreshold(e.target.value)} /></label>
          <Button disabled={busy || !valid} onClick={() => run("refresh")}>{l("Read latest batch", "قراءة الدفعة الأخيرة")}</Button>
          <Button variant="outline" disabled={busy} onClick={() => confirm ? run("disconnect") : setConfirm(true)}>{confirm ? l("Confirm disconnection", "تأكيد فصل الجهاز") : l("Disconnect", "فصل الجهاز")}</Button>
          {confirm && <Button variant="ghost" onClick={() => setConfirm(false)}>{l("Cancel", "إلغاء")}</Button>}
        </div>
        <div className="grid gap-4 md:grid-cols-2">
          <div className="fleet-metric space-y-2">
            <h3 className="flex items-center gap-2 font-semibold"><MapPin size={18}/>{l("Traccar positions","مواقع Traccar")}</h3>
            {position ? <>
              <bdi dir="ltr">{position.latitude}, {position.longitude}</bdi>
              <p>{date(position.eventTimeUtc)} · {Math.max(0,Math.floor((Date.parse(position.observedOnUtc ?? position.providerReceivedUtc)-Date.parse(position.eventTimeUtc))/60000))} {l("min ago at refresh", "دقيقة عند التحديث")}</p>
              <p>{l("Received", "وقت الاستلام")} {date(position.providerReceivedUtc)}</p>
              <p>{l("Positions", "عدد المواقع")} {report.positions?.length}</p>
            </> : <p>{report.location === "unavailable" ? l("Provider offline or consent unavailable.", "المزوّد غير متصل أو تعذّر التحقق من الموافقة.") : noData}</p>}
          </div>
          <div className="fleet-metric space-y-2">
            <h3 className="flex items-center gap-2 font-semibold"><Activity size={18}/>{l("OBD-II readings","قراءات OBD-II")}</h3>
            {report.ingestion && !["ok","disabled"].includes(report.ingestion) && <p>{l("New capture unavailable. Showing saved evidence only.", "تعذرت القراءة الجديدة. تُعرض البيانات المحفوظة فقط.")}</p>}
            {capture ? <>
              <p>{date(capture.eventTimeUtc)}</p>
              {capture.readings.map(r => <div key={r.pid}>
                {r.pid==="05" ? l("Coolant", "سائل التبريد") : r.pid==="0C" ? l("Engine speed","دوران المحرك") : r.pid==="0D" ? l("Vehicle speed","السرعة") : r.pid} · {r.status==="reported" ? <bdi>{r.value} {r.unit}</bdi> : r.status==="unsupported" ? l("Unsupported","غير مدعوم") : l("Missing or invalid","مفقود أو غير صالح")}
              </div>)}
              <p>{l("Trouble codes","رموز الأعطال")} · {capture.troubleCodes.map(x => x.code).join(", ") || (capture.troubleCodeStatus === "empty" ? l("None reported","لم تُسجل رموز") : l("Unavailable","غير متاح"))}</p>
              <p>{l("Expires", "تنتهي في")} {date(capture.expiresUtc)}</p>
            </> : <p>{noData}</p>}
          </div>
        </div>
        <h3 className="font-semibold">{l("Driver speed samples", "عيّنات سرعة السائق")}</h3>
        {speed ? <>
          <p>{l("Driver reference","مرجع السائق")} <bdi>{report.driverId}</bdi> · {date(speed.fromInclusiveUtc)} – {date(speed.untilExclusiveUtc)}</p>
          <p>{l("Observed","مرصودة")} {speed.reportedCount} · {l("Above","تجاوزت")} {speed.thresholdKmh} {l("km/h","كم/س")} · {speed.aboveThresholdCount ?? "—"} · {l("Maximum","الأعلى")} {speed.highestObservedKmh ?? "—"} {l("km/h","كم/س")}</p>
          <p>{l("Missing","مفقودة")} {speed.missingCount} · {l("Unsupported","غير مدعومة")} {speed.unsupportedCount} · {l("Invalid","غير صالحة")} {speed.invalidCount}</p>
          <p>{l("Samples cannot establish duration or safety.", "لا تثبت العينات مدة التجاوز أو سلامة القيادة.")}</p>
        </> : <p>{l("Requires verified driver attribution and complete evidence for the interval.", "يلزم إثبات ارتباط السائق واكتمال بيانات الفترة.")}</p>}
      </>}
    </div>
  </FleetSection>;
}
