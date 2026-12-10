import { apiFetch } from "@/lib/api-client";
import { decodeJwt, isTokenExpired } from "@/auth/jwt";
import { tokenStore } from "@/auth/token-store";

export type ReportFormat = "pdf" | "xlsx" | "csv" | "print";
export type Parameters = { from?: string; to?: string; status?: string; priority?: string; unitId?: string; vehicleId?: string; page?: number; pageSize?: number };
export type Definition = { id: string; name: string; description: string; columns: { key: string; label: string; type: string }[];
  formats: ReportFormat[]; filters: string[]; maxPreviewSize: number; maxExportRows: number; permissions: string[] };
export type Result = { rows: (string | number | boolean | null)[][]; totalCount: number; totals: { label: string; value: number }[] };
const mediaTypes: Record<ReportFormat, string> = {
  csv: "text/csv",
  xlsx: "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
  pdf: "application/pdf",
  print: "text/html",
};

export function isReportFile(file: Blob, format: ReportFormat) {
  return file.size > 0 && file.type.split(";", 1)[0] === mediaTypes[format];
}

export function captureReportSession(controller: AbortController, fleet = false) {
  const activeScope = () => {
    const claims = decodeJwt(tokenStore.getAccessToken());
    const permissions = tokenStore.getPermissions();
    if (!claims?.sub || !permissions.includes("Permissions.Reporting.View") ||
        !permissions.includes("Permissions.Reporting.Export") || (fleet && !permissions.includes("Permissions.Fleet.View"))) return null;
    return JSON.stringify([tokenStore.getTenant(), claims.sub, claims.tenant, claims.act_sub, claims.act_tenant]);
  };
  const scope = activeScope();
  const sameScope = () => !controller.signal.aborted && scope !== null && activeScope() === scope;
  const expired = () => isTokenExpired(decodeJwt(tokenStore.getAccessToken()), 0);
  const canStart = () => sameScope() && (!expired() || Boolean(tokenStore.getRefreshToken()));
  const isCurrent = () => sameScope() && !expired();
  const stop = tokenStore.subscribe(() => { if (!sameScope()) controller.abort(); });
  return { canStart, isCurrent, stop };
}

export const listReports = () => apiFetch<Definition[]>("/api/v1/reports");
export const listUnits = (id: string) => apiFetch<{ id: string; name: string }[]>("/api/v1/reports/"+encodeURIComponent(id)+"/units");
export const preview = (id: string, parameters: Parameters, signal?: AbortSignal) =>
  apiFetch<Result>("/api/v1/reports/"+encodeURIComponent(id)+"/preview", { method:"POST", body: JSON.stringify(parameters), signal });
export const exportReport = ({ id, format, parameters, signal }: { id: string; format: ReportFormat; parameters: Parameters; signal?: AbortSignal }) =>
  apiFetch<Blob>("/api/v1/reports/"+encodeURIComponent(id)+"/export/"+format,
    { method:"POST", body: JSON.stringify(parameters), responseType:"blob", timeoutMs:310000, signal });
