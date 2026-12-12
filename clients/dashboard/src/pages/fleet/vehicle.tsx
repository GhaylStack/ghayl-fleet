import { DevicePanel } from "./device-panel";
import { useState } from "react";
import { Link, useParams, useSearchParams } from "react-router-dom";
import { useQuery } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import QRCode from "qrcode";
import {
  ArrowLeft,
  CarFront,
  Copy,
  Download,
  Pencil,
  Plus,
  QrCode,
} from "lucide-react";
import { toast } from "sonner";
import { fleetVehicle, type FleetRecord, type Resource } from "@/api/fleet";
import { EntityPageHeader } from "@/components/list/entity-shell";
import { Button } from "@/components/ui/button";
import {
  FieldValue,
  FleetError,
  FleetLoading,
  FleetSection,
  StatusBadge,
} from "./ui";
import { useFleetError } from "./hooks";
import { useFleet } from "./context";
import { fleetKey, type ColumnSpec } from "./model";
import { ResourceEditor } from "./editor";
import { ResourcePage } from "./resources";
import { TirePanel } from "./tires";
export function VehiclePage() {
  const { id = "" } = useParams();
  const { tenant, can, settings } = useFleet();
  const { t } = useTranslation("fleet");
  const [params, setParams] = useSearchParams();
  const query = useQuery({
    queryKey: ["fleet", tenant, "vehicle", id],
    queryFn: () => fleetVehicle(id),
  });
  const [editing, setEditing] = useState(false);
  const [adding, setAdding] = useState<Resource | null>(null);
  const tab = params.get("tab") ?? "details";
  const tabs = [
    "details",
    "trips",
    "work-orders",
    "service-plans",
    "maintenance-rules",
    "inspections",
    "fuel-entries",
    "expenses",
    "warranties",
    "assignments",
    "tires",
    "qr",
  ];
  if (query.isPending) return <FleetLoading />;
  if (query.isError)
    return (
      <FleetError error={query.error} retry={() => void query.refetch()} />
    );
  const vehicle = query.data;
  const record: FleetRecord = { ...vehicle };
  const columns: ColumnSpec[] = [
    { name: "code" },
    { name: "registration" },
    { name: "make" },
    { name: "model" },
    { name: "year" },
    { name: "kind", type: "enum" },
    { name: "fuelType", type: "enum" },
    { name: "ownership", type: "enum" },
    { name: "odometerKm", type: "distance" },
    { name: "engineHours" },
    { name: "seats" },
    { name: "registrationExpiry", type: "date" },
    { name: "insuranceExpiry", type: "date" },
  ];
  return (
    <div className="space-y-5">
      <Link
        to="/fleet/vehicles"
        className="fleet-link inline-flex items-center gap-2 text-xs"
      >
        <ArrowLeft className="size-3.5 rtl:rotate-180" />
        {t("common.back")}
      </Link>
      <EntityPageHeader
        icon={CarFront}
        title={`${vehicle.code} · ${vehicle.registration}`}
        description={`${vehicle.make} ${vehicle.model} · ${vehicle.year}`}
      >
        <StatusBadge value={vehicle.technicalStatus} />
        {can("Manage") && (
          <Button variant="outline" size="sm" onClick={() => setEditing(true)}>
            <Pencil className="size-4" />
            {t("vehicles.edit")}
          </Button>
        )}
      </EntityPageHeader>
      <nav className="fleet-tabs" aria-label={t("common.record")}>
        {tabs.map((value) => (
          <Link
            key={value}
            className="fleet-tab"
            aria-current={tab === value ? "page" : undefined}
            to={`?tab=${value}`}
            onClick={(event) => {
              event.preventDefault();
              setParams({ tab: value });
            }}
          >
            {t(
              value === "details"
                ? "vehicle.overview"
                : value === "qr"
                  ? "vehicle.qr"
                  : value === "tires"
                    ? "vehicle.tires"
                    : fleetKey(`${value}.title`),
            )}
          </Link>
        ))}
      </nav>
      {tab === "details" && (
        <>
          <FleetSection title={t("vehicle.quickActions")}>
            <div className="flex flex-wrap gap-2">
              {[
                { resource: "work-orders" as const, permission: "Maintain" },
                { resource: "inspections" as const, permission: "Maintain" },
                { resource: "fuel-entries" as const, permission: "Dispatch" },
                { resource: "service-plans" as const, permission: "Maintain" },
                { resource: "maintenance-rules" as const, permission: "Maintain" },
                { resource: "expenses" as const, permission: "Manage" },
                { resource: "warranties" as const, permission: "Maintain" },
              ]
                .filter(
                  (action) =>
                    can(action.permission) &&
                    (action.resource !== "fuel-entries" ||
                      vehicle.fuelType !== "electric"),
                )
                .map((action) => (
                  <Button
                    variant="outline"
                    size="sm"
                    key={action.resource}
                    onClick={() => setAdding(action.resource)}
                  >
                    <Plus className="size-4" />
                    {t(fleetKey(`${action.resource}.add`))}
                  </Button>
                ))}
              <Button
                variant="ghost"
                size="sm"
                onClick={() => setParams({ tab: "qr" })}
              >
                <QrCode className="size-4" />
                {t("vehicle.qr")}
              </Button>
            </div>
          </FleetSection>
          <FleetSection>
            <dl className="grid grid-cols-2 gap-x-6 gap-y-5 lg:grid-cols-3">
              {columns.map((column) => (
                <div key={column.name}>
                  <dt className="text-xs text-[var(--color-muted-foreground)]">
                    {t(fleetKey(`field.${column.name}`), {
                      unit: t(fleetKey(`unit.${settings.distanceUnit}`)),
                    })}
                  </dt>
                  <dd className="mt-1.5 text-sm font-medium">
                    <FieldValue column={column} value={record[column.name]} />
                  </dd>
                </div>
              ))}
            </dl>
          </FleetSection>
          <DevicePanel key={tenant + id} vehicleId={id} />
          <FleetSection title={t("vehicle.notes")}>
            <p className="whitespace-pre-wrap text-sm leading-relaxed text-[var(--color-muted-foreground)]">
              {vehicle.notes || t("vehicle.noNotes")}
            </p>
          </FleetSection>
        </>
      )}
      {tabs.includes(tab) && !["details", "tires", "qr"].includes(tab) && (
        <ResourcePage
          key={tab}
          resource={tab as Resource}
          vehicleId={id}
          embedded
        />
      )}
      {tab === "tires" && <TirePanel vehicleId={id} workOrderId={params.get("workOrderId") ?? undefined} />}
      {tab === "qr" && <VehicleQr id={id} code={vehicle.code} />}
      {editing && (
        <ResourceEditor
          resource="vehicles"
          record={record}
          onClose={() => setEditing(false)}
        />
      )}
      {adding && (
        <ResourceEditor
          resource={adding}
          vehicleId={id}
          onClose={() => setAdding(null)}
        />
      )}
    </div>
  );
}
function VehicleQr({ id, code }: { id: string; code: string }) {
  const { t } = useTranslation("fleet");
  const describe = useFleetError();
  const url = new URL(`/fleet/vehicles/${id}`, window.location.origin).href;
  const qr = useQuery({
    queryKey: ["fleet-qr", url],
    queryFn: () =>
      QRCode.toDataURL(url, {
        width: 320,
        margin: 3,
        errorCorrectionLevel: "M",
        color: { dark: "#071827", light: "#ffffff" },
      }),
    staleTime: Infinity,
  });
  return (
    <FleetSection title={t("vehicle.qr")}>
      <div className="flex flex-col items-start gap-6 sm:flex-row sm:items-center">
        {qr.data ? (
          <img
            src={qr.data}
            width={240}
            height={240}
            alt={t("vehicle.qr")}
            className="rounded-xl border border-[var(--color-border)] bg-white"
          />
        ) : qr.isError ? (
          <FleetError error={qr.error} retry={() => void qr.refetch()} />
        ) : (
          <p role="status">{t("common.loading")}</p>
        )}
        <div className="max-w-lg space-y-4">
          <p className="text-sm leading-relaxed text-[var(--color-muted-foreground)]">
            {t("vehicle.qrHint")}
          </p>
          <p className="break-all text-xs" dir="ltr">
            {url}
          </p>
          <div className="flex flex-wrap gap-2">
            {qr.data && (
              <Button asChild variant="outline">
                <a
                  href={qr.data}
                  download={`fleet-${code.replace(/[^a-zA-Z0-9_-]/g, "_")}-qr.png`}
                >
                  <Download className="size-4" />
                  {t("vehicle.downloadQr")}
                </a>
              </Button>
            )}
            <Button
              variant="outline"
              onClick={() =>
                void navigator.clipboard
                  .writeText(url)
                  .then(() => toast.success(t("vehicle.linkCopied")))
                  .catch((error) => toast.error(describe(error)))
              }
            >
              <Copy className="size-4" />
              {t("vehicle.copyLink")}
            </Button>
          </div>
        </div>
      </div>
    </FleetSection>
  );
}
