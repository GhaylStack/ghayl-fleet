import { useState } from "react";
import { useTranslation } from "react-i18next";
import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api-client";
import type { MaintenanceOutlook } from "./maintenance-outlook-model";
import { useFleet } from "./context";
import { fromCanonical, fleetKey } from "./model";
import { useFleetFormat } from "./hooks";

type Brief = {status: string; sources: {kind: string; id: string; revision: number; at: string; odometerKm: number}[]};
export function OutlookBrief({evidence}: Pick<MaintenanceOutlook,"evidence">) {
  const { t, i18n } = useTranslation("fleet");
  const ar = i18n.language.startsWith("ar");
  const {settings} = useFleet();
  const format = useFleetFormat();
  const [brief,setBrief]=useState<Brief>();
  const [busy,setBusy]=useState(false);
  async function request() {
    setBusy(true);
    setBrief(undefined);
    try {
      const response = await apiFetch<Brief>("/api/v1/fleet/maintenance-rules/"+encodeURIComponent(evidence.rule.ruleId)+"/brief",{method:"POST",cache:"no-store"});
      if (response.sources.some(s => !(s.kind==="trip" ? evidence.trips : evidence.maintenance).some(x=>x.id===s.id && x.revision===s.revision))) {
        setBrief({status:"changed",sources:[]});
      } else setBrief(response);
    } catch { setBrief({status:"unavailable",sources:[]}); }
    finally { setBusy(false); }
  }
  return <div className="space-y-2 text-sm">
    <p>{ar?"ملخص اختياري من Ghayl AI. يرسل تواريخ وقراءات العدّاد إلى المهايئ المحلي عند الطلب.":"Optional Ghayl AI highlights. On request, the local adapter receives dates and odometer readings."}</p>
    <Button type="button" variant="outline" size="sm" disabled={busy} onClick={request}>{busy?"…":ar?"تلخيص السجلات بالمصادر":"Summarize with sources"}</Button>
    {brief && <div role="status">
      {brief.status==="disabled" ? (ar?"لم يُهيّأ التكامل لمساحة العمل.":"Integration is not configured for this workspace.") :
       brief.status==="insufficient" ? (ar?"لا توجد تغطية كافية.":"Insufficient evidence.") :
       brief.status!=="ok" ? (ar?"تعذّر التلخيص. حدّث القراءات وحاول مجددًا.":"Summary unavailable. Refresh readings and retry.") :
       <><p>{ar?"قراءات مختارة للمراجعة فقط. لا تثبت عطلًا.":"Selected readings for review. These cannot establish a fault."}</p>
       <ol>{brief.sources.map(s=><li key={s.kind+s.id} className="break-words">
          {s.kind==="trip"?t("trips.title"):t("work-orders.title")} · <bdi>{s.at}</bdi> · <bdi>{format.number(fromCanonical(s.odometerKm,"odometerKm",settings),3)} {t(fleetKey("unit."+settings.distanceUnit))}</bdi> · <bdi>{s.id}</bdi>
       </li>)}</ol></>}
    </div>}
  </div>;
}
