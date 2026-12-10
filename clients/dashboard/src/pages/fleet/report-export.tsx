import { useEffect, useRef, useState } from "react";
import { useTranslation } from "react-i18next";
import { Download } from "lucide-react";
import { captureReportSession, exportReport, isReportFile } from "@/api/reports";
import { useAuth } from "@/auth/use-auth";
import { Button } from "@/components/ui/button";
import { downloadFile } from "./csv";
import { useFleet } from "./context";
import { FleetError } from "./ui";

type ReportExportProps = {
  id: "fleet-summary" | "fleet-costs";
  from: string;
  to: string;
  vehicleId?: string;
  disabled: boolean;
};

const formats = ["csv", "xlsx", "pdf"] as const;
type ExportFormat = (typeof formats)[number];

export function FleetReportExport(props: ReportExportProps) {
  const { tenant } = useFleet();
  const { user, impersonation } = useAuth();
  if (!user?.permissions.includes("Permissions.Fleet.View") ||
      !user.permissions.includes("Permissions.Reporting.View") ||
      !user.permissions.includes("Permissions.Reporting.Export")) return null;

  return <ReportDownloads key={JSON.stringify([tenant, user.id, impersonation?.actorUserId,
    props.id, props.from, props.to, props.vehicleId])} {...props} />;
}

function ReportDownloads({ id, from, to, vehicleId, disabled }: ReportExportProps) {
  const { t } = useTranslation("fleet");
  const request = useRef<AbortController | null>(null);
  const [pending, setPending] = useState<ExportFormat | null>(null);
  const [error, setError] = useState<unknown>(null);
  useEffect(() => () => request.current?.abort(), []);

  async function download(format: ExportFormat) {
    if (request.current || disabled) return;
    const controller = new AbortController();
    const session = captureReportSession(controller, true);
    if (!session.canStart()) {
      session.stop();
      setError(t("reports.exportSession"));
      return;
    }
    request.current = controller;
    setError(null);
    setPending(format);
    try {
      const blob = await exportReport({ id, format, parameters: { from, to, vehicleId }, signal: controller.signal });
      const filename = id === "fleet-summary" ? "fleet-report" : id;
      if (!session.isCurrent()) return;
      if (!isReportFile(blob, format)) {
        setError(t("reports.invalidExport"));
        return;
      }
      downloadFile(blob, `${filename}-${from}-${to}.${format}`);
    } catch (failure) {
      if (session.isCurrent()) setError(failure);
    } finally {
      session.stop();
      request.current = null;
      setPending(null);
    }
  }

  return <div className="space-y-2">
    <div className="flex flex-wrap gap-2" role="group" aria-label={t(id === "fleet-summary" ? "reports.exportFormats" : "costs.export")}>
      {formats.map(format => <Button key={format} variant="outline" size="sm" disabled={disabled || pending != null}
        aria-label={t("reports.exportFormat", { format: format.toUpperCase() })} onClick={() => void download(format)}>
        <Download className="size-4" aria-hidden="true" />
        {format.toUpperCase()}
      </Button>)}
    </div>
    {pending && <p role="status" className="text-sm text-muted-foreground">{t("reports.exportPending")}</p>}
    {error != null && <FleetError error={error} />}
  </div>;
}
