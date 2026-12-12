import { FuelCardPanel } from "./fuel-card-candidate";
import { TripRoutePanel } from "./trip-route";
import { useDeferredValue, useMemo, useState } from "react";
import { Link, useNavigate, useSearchParams } from "react-router-dom";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import {
  Download,
  Eye,
  FileUp,
  History,
  Pencil,
  Plus,
  Printer,
  RefreshCw,
} from "lucide-react";
import { toast } from "sonner";
import {
  fleetExport,
  fleetList,
  fleetMovements,
  fleetRunMaintenance,
  type FleetRecord,
  type InspectionItem,
  type Resource,
} from "@/api/fleet";
import { useAuth } from "@/auth/use-auth";
import { decodeJwt } from "@/auth/jwt";
import { tokenStore } from "@/auth/token-store";
import { Button } from "@/components/ui/button";
import { EntityPageHeader, EntitySearch } from "@/components/list/entity-shell";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { resourceSpecs, fleetKey, type ColumnSpec } from "./model";
import {
  FieldValue,
  FleetEmpty,
  FleetError,
  FleetLoading,
  FleetPager,
  FleetTable,
  StatusBadge,
  ValueLabel,
} from "./ui";
import { useFleetError, useFleetFormat } from "./hooks";
import { useFleet } from "./context";
import { ActionDialog, ResourceEditor } from "./editor";
import { recordActions, type FleetAction } from "./actions";
import { ImportDialog } from "./import-dialog";
import { downloadFile } from "./csv";
import { PurchasingPanel } from "./purchasing";
import { ServiceTemplateLibrary } from "./service-template-library";
import { purchasingCopy } from "./purchasing-copy";
import { fleetPreferenceKey } from "./preferences";
import { RuleTemplatePanel } from "./rule-template";
import { MaintenanceOutlookPanel } from "./maintenance-outlook";
import { VehicleViews } from "./vehicle-views";
import { printVehicleCsv } from "./vehicle-print";
import { TripCalendarPanel } from "./trip-calendar";
import { useTripCalendarCopy } from "./trip-calendar-copy";

type ResourcePageProps = {
  resource: Resource;
  vehicleId?: string;
  embedded?: boolean;
};

export function ResourcePage(props: ResourcePageProps) {
  const { tenant } = useFleet();
  const { user, impersonation } = useAuth();
  const preferenceKey = props.resource === "vehicles"
    ? fleetPreferenceKey(tenant, user?.id, "vehicle-filter-views")
    : null;
  const viewer = preferenceKey && impersonation ? `${preferenceKey}:impersonation` : preferenceKey;
  return <ResourceContent {...props} key={viewer}
    vehicleViewer={viewer} vehicleViewPreference={impersonation ? null : preferenceKey} />;
}

function ResourceContent({
  resource,
  vehicleId: scopedVehicleId,
  embedded = false,
  vehicleViewer,
  vehicleViewPreference,
}: ResourcePageProps & {
  vehicleViewer: string | null;
  vehicleViewPreference: string | null;
}) {
  const { t, i18n } = useTranslation("fleet");
  const calendarCopy = useTripCalendarCopy();
  const { tenant, can, settings } = useFleet();
  const { user, impersonation } = useAuth();
  const client = useQueryClient();
  const navigate = useNavigate();
  const describe = useFleetError();
  const [params, setParams] = useSearchParams();
  const vehicleId = scopedVehicleId ?? params.get("vehicleId") ?? undefined;
  const alertId = !embedded && ["drivers", "parts", "service-plans"].includes(resource)
    ? params.get("alertId") : null;
  const spec = resourceSpecs[resource];
  const [search, setSearch] = useState("");
  const [status, setStatus] = useState(params.get("status") ?? "");
  const [page, setPage] = useState(1);
  const deferred = useDeferredValue(search);
  const vehicleInputs = useMemo(() => ({ search, technicalStatus: status }), [search, status]);
  const vehicleFilters = useDeferredValue(vehicleInputs);
  const listParams = {
    page,
    pageSize: 20,
    vehicleId,
    ...(alertId ? { alertId } : {}),
    ...(resource === "vehicles" ? vehicleFilters : { search: deferred, status }),
  };
  const [editor, setEditor] = useState<FleetRecord | "new" | null>(null);
  const [detail, setDetail] = useState<FleetRecord | null>(null);
  const [command, setCommand] = useState<{
    record: FleetRecord;
    action: FleetAction;
  } | null>(null);
  const [importing, setImporting] = useState(false);
  const [exporting, setExporting] = useState(false);
  const [movements, setMovements] = useState<FleetRecord | null>(null);
  const [showPurchasing, setShowPurchasing] = useState(false);
  const [showTripCalendar, setShowTripCalendar] = useState(false);
  const showStockPanel = resource === "parts" && !embedded;
  const tripCalendarAvailable = resource === "trips" && !embedded && can("View");
  const runMaintenance = useMutation({
    mutationFn: () => fleetRunMaintenance(vehicleId),
    onSuccess: async () => { await client.invalidateQueries({ queryKey: ["fleet", tenant] }); },
  });
  const query = useQuery({
    queryKey: ["fleet", tenant, resource, listParams, vehicleViewer, user?.id, impersonation?.actorUserId],
    queryFn: () => fleetList(resource, listParams),
  });
  const rows = (query.data?.items ?? []) as unknown as FleetRecord[];
  const vehicleFiltersReady = vehicleFilters === vehicleInputs && query.isSuccess;
  const canCreate = spec.fields.length > 0 && can(spec.permission);
  const recordToEdit = typeof editor === "object" ? editor : null;
  const openNew = editor === "new" || (params.get("add") === "1" && canCreate);
  const closeEditor = () => {
    setEditor(null);
    if (params.has("add")) {
      const next = new URLSearchParams(params);
      next.delete("add");
      setParams(next, { replace: true });
    }
  };
  const exportVehicles = async (format: "csv" | "print") => {
    setExporting(true);
    try {
      const file = await fleetExport(vehicleFilters);
      if (format === "csv") downloadFile(file, "fleet-vehicles.csv");
      else {
        const csv = await file.text();
        const claims = decodeJwt(tokenStore.getAccessToken());
        if (!claims || claims.tenant !== tenant || claims.sub !== user?.id ||
            (claims.act_sub ?? null) !== (impersonation?.actorUserId ?? null)) return;
        printVehicleCsv(csv, t("export.printVehicles"), i18n.language,
          column => t(fleetKey(`field.${column}`), { defaultValue: column, unit: "km" }));
      }
    } catch (error) {
      toast.error(describe(error));
    } finally {
      setExporting(false);
    }
  };
  const actions = (row: FleetRecord) => (
    <>
      {resource === "maintenance-rules" && Boolean(row.activeWorkOrderId) && <Button asChild size="sm" variant="outline">
        <Link to={`/fleet/work-orders?vehicleId=${row.vehicleId}`}>{t("maintenance.openWorkOrder")}</Link>
      </Button>}
      {resource === "vehicles" ? (
        <Button
          asChild
          variant="ghost"
          size="icon-sm"
          aria-label={t("common.view")}
        >
          <Link to={`/fleet/vehicles/${row.id}`}>
            <Eye className="size-4" />
          </Link>
        </Button>
      ) : (
        <Button
          variant="ghost"
          size="icon-sm"
          aria-label={t("common.view")}
          onClick={() => setDetail(row)}
        >
          <Eye className="size-4" />
        </Button>
      )}
      {spec.editable && can(spec.permission) && (
        <Button
          variant="ghost"
          size="icon-sm"
          aria-label={t("common.edit")}
          onClick={() => setEditor(row)}
        >
          <Pencil className="size-3.5" />
        </Button>
      )}
      {recordActions(resource, row)
        .filter((action) => can(action.permission))
        .map((action) => (
          <Button
            key={action.action}
            variant="outline"
            size="xs"
            onClick={() => setCommand({ record: row, action })}
          >
            {t(action.key)}
          </Button>
        ))}
      {resource === "parts" && (
        <Button
          variant="ghost"
          size="icon-sm"
          aria-label={t("action.movements")}
          onClick={() => setMovements(row)}
        >
          <History className="size-4" />
        </Button>
      )}
    </>
  );
  return (
    <div className="space-y-5">
      <EntityPageHeader
        icon={spec.icon}
        title={t(fleetKey(`${resource}.title`))}
        total={query.data?.totalCount}
        description={
          !embedded ? t(fleetKey(`${resource}.description`)) : undefined
        }
      >
        {showStockPanel && (
          <Button size="sm" variant="outline" aria-expanded={showPurchasing}
            aria-controls={showPurchasing ? "fleet-purchasing" : undefined}
            onClick={() => setShowPurchasing(current => !current)}>
            {purchasingCopy(i18n.language).panel}
          </Button>
        )}
        {tripCalendarAvailable && <Button size="sm" variant="outline" aria-expanded={showTripCalendar}
          aria-controls={showTripCalendar ? "fleet-trip-calendar" : undefined}
          onClick={() => setShowTripCalendar(previous => !previous)}>{calendarCopy("title")}</Button>}
        {resource === "maintenance-rules" && can("Maintain") && <Button size="sm" variant="outline"
          disabled={runMaintenance.isPending} onClick={() => runMaintenance.mutate()}>{t("maintenance.run")}</Button>}
        {resource === "vehicles" && (
          <>
            <Button
              variant="outline"
              size="sm"
              disabled={exporting || !vehicleFiltersReady}
              aria-label={t("export.vehicles")}
              onClick={() => void exportVehicles("csv")}
            >
              <Download className="size-4" />
              <span className="hidden sm:inline">{t("export.vehicles")}</span>
            </Button>
            <Button variant="outline" size="sm" disabled={exporting || !vehicleFiltersReady}
              aria-label={t("export.printVehicles")} onClick={() => void exportVehicles("print")}>
              <Printer className="size-4" />
              <span className="hidden sm:inline">{t("export.printVehicles")}</span>
            </Button>
            {can("Manage") && (
              <Button
                variant="outline"
                size="sm"
                aria-label={t("import.title")}
                onClick={() => setImporting(true)}
              >
                <FileUp className="size-4" />
                <span className="hidden sm:inline">{t("import.title")}</span>
              </Button>
            )}
          </>
        )}
        {canCreate && (
          <Button size="sm" onClick={() => setEditor("new")}>
            <Plus className="size-4" />
            {t(fleetKey(`${resource}.add`))}
          </Button>
        )}
      </EntityPageHeader>
      {showStockPanel && showPurchasing && <PurchasingPanel />}
      {tripCalendarAvailable && showTripCalendar && <div id="fleet-trip-calendar"
        key={JSON.stringify([tenant, user?.id, impersonation?.actorUserId])}><TripCalendarPanel /></div>}
      {!embedded && resource === "fuel-entries" && <FuelCardPanel key={tenant} />}
      {resource === "maintenance-rules" && !embedded && <ServiceTemplateLibrary key={tenant} />}
      {resource === "maintenance-rules" && <p className="text-sm leading-relaxed text-[var(--color-muted-foreground)]">{t("maintenance.scheduleHint")}</p>}
      {resource === "maintenance-rules" && runMaintenance.data && <p role="status" className="rounded-xl bg-[var(--color-primary-soft)] p-4 text-sm">
        {t("maintenance.runResult", { evaluated: runMaintenance.data.evaluatedCount, created: runMaintenance.data.createdCount,
          active: runMaintenance.data.skippedActiveCount, retired: runMaintenance.data.skippedRetiredCount })}
      </p>}
      {runMaintenance.isError && <FleetError error={runMaintenance.error} />}
      {alertId && <div className="flex flex-wrap items-center justify-between gap-2 rounded-xl bg-[var(--color-primary-soft)] px-4 py-2 text-sm">
        <p role="status">{i18n.language.startsWith("ar") ? "السجل المرتبط بالتنبيه" : "Record linked to the alert"}</p>
        <Button type="button" size="sm" variant="outline" onClick={() => {
          const next = new URLSearchParams(params);
          next.delete("alertId");
          next.delete("status");
          setParams(next, { replace: true });
          setPage(1);
          setSearch("");
          setStatus("");
        }}>
          {i18n.language.startsWith("ar") ? "عرض جميع السجلات" : "Show all records"}
        </Button>
      </div>}
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center">
        <div className="min-w-0 flex-1">
          <EntitySearch
            value={search}
            onChange={(value) => {
              setSearch(value);
              setPage(1);
            }}
            placeholder={t("common.search")}
          />
        </div>
        {spec.statuses && (
          <div className="min-w-0 sm:w-48 sm:shrink-0">
            <select
              aria-label={t("common.status")}
              className="fleet-input"
              value={status}
              onChange={(event) => {
                setStatus(event.target.value);
                setPage(1);
              }}
            >
              <option value="">{t("common.all")}</option>
              {spec.statuses.map((value) => (
                <option key={value} value={value}>
                  {t(fleetKey(`value.${value}`))}
                </option>
              ))}
            </select>
          </div>
        )}
        <Button
          variant="outline"
          size="icon"
          aria-label={t("common.refresh")}
          disabled={query.isFetching}
          onClick={() => void query.refetch()}
        >
          <RefreshCw
            className={query.isFetching ? "size-4 animate-spin" : "size-4"}
          />
        </Button>
      </div>
      {vehicleViewPreference && !embedded && (
        <VehicleViews
          preferenceKey={vehicleViewPreference}
          filters={vehicleFilters}
          ready={vehicleFiltersReady}
          onApply={({ search: nextSearch, technicalStatus }) => {
            setSearch(nextSearch);
            setStatus(technicalStatus);
            setPage(1);
          }}
        />
      )}
      {["trips", "assignments"].includes(resource) && (
        <p className="text-xs text-[var(--color-muted-foreground)]">
          {t("common.inWorkspaceTime", { timeZone: settings.timeZone })}
        </p>
      )}
      {query.isPending ? (
        <FleetLoading />
      ) : query.isError ? (
        <FleetError error={query.error} retry={() => void query.refetch()} />
      ) : rows.length ? (
        <>
          <FleetTable
            rows={rows}
            columns={spec.columns.filter(
              (column) => !scopedVehicleId || column.name !== "vehicleId",
            )}
            caption={t(fleetKey(`${resource}.title`))}
            actions={actions}
            onOpen={(row) =>
              resource === "vehicles"
                ? navigate(`/fleet/vehicles/${row.id}`)
                : setDetail(row)
            }
          />
          <FleetPager
            page={page}
            total={query.data.totalCount}
            pageSize={20}
            onPage={setPage}
          />
        </>
      ) : (
        <FleetEmpty filtered={Boolean(search || status)}>
          {canCreate && (
            <Button variant="outline" onClick={() => setEditor("new")}>
              <Plus className="size-4" />
              {t(fleetKey(`${resource}.add`))}
            </Button>
          )}
        </FleetEmpty>
      )}
      {(openNew || recordToEdit) && (
        <ResourceEditor
          key={recordToEdit?.id ?? "new"}
          resource={resource}
          record={recordToEdit ?? undefined}
          vehicleId={vehicleId}
          onClose={closeEditor}
        />
      )}
      {detail && (
        <RecordDialog
          resource={resource}
          record={detail}
          onClose={() => setDetail(null)}
          actions={actions(detail)}
        />
      )}
      {command && (
        <ActionDialog
          key={JSON.stringify([tenant, user?.id, impersonation?.actorUserId, settings.distanceUnit])}
          resource={resource}
          record={command.record}
          action={command.action}
          onClose={() => {
            setCommand(null);
            setDetail(null);
          }}
        />
      )}
      {importing && <ImportDialog onClose={() => setImporting(false)} />}
      {movements && (
        <MovementDialog record={movements} onClose={() => setMovements(null)} />
      )}
    </div>
  );
}
function RecordDialog({
  resource,
  record,
  onClose,
  actions,
}: {
  resource: Resource;
  record: FleetRecord;
  onClose: () => void;
  actions: React.ReactNode;
}) {
  const { t } = useTranslation("fleet");
  const { can, settings } = useFleet();
  const fields = Object.entries(record).filter(
    ([key, value]) =>
      ![
        "id",
        "entityId",
        "revision",
        "items",
        "unitId",
        "beneficiaryUnitId",
        "driverId",
        "workOrderId",
        "activeWorkOrderId",
        "partId",
      ].includes(key) &&
      value !== null &&
      value !== "",
  );
  const columns = resourceSpecs[resource].columns;
  const detect = (name: string): ColumnSpec =>
    columns.find((col) => col.name === name) ?? {
      name,
      type:
        name.endsWith("OnUtc") || name.endsWith("Utc")
          ? "datetime"
          : name.endsWith("Expiry") || ["dueDate", "nextDueDate", "startsOn", "expiresOn", "incurredOn"].includes(name)
            ? "date"
            : name.endsWith("Cost")
              ? "money"
              : name.endsWith("Km")
                ? "distance"
                : name === "vehicleId"
                  ? "vehicle"
                  : name === "status" || name === "technicalStatus"
                    ? "status"
                    : name === "fuelType" ||
                        name === "kind" ||
                        name === "ownership" ||
                        name === "priority" ||
                        name === "scope" ||
                        name === "category"
                      ? "enum"
                      : typeof record[name] === "boolean"
                        ? "boolean"
                        : "text",
    };
  return (
    <Dialog
      open
      onOpenChange={(open) => {
        if (!open) onClose();
      }}
    >
      <DialogContent className="max-h-[calc(100dvh-2rem)] overflow-y-auto sm:max-w-2xl">
        <DialogHeader>
          <DialogTitle>
            {String(
              record.title ??
                record.name ??
                record.reference ??
                t("common.record"),
            )}
          </DialogTitle>
          <DialogDescription>
            {t(fleetKey(`${resource}.title`))}
          </DialogDescription>
        </DialogHeader>
        <div className="fleet-form-body space-y-5">
          {resource === "trips" && <TripRoutePanel record={record} />}
          {resource === "maintenance-rules" && <RuleTemplatePanel key={"template-" + record.id} record={record} onClose={onClose} />}
          {resource === "maintenance-rules" && <MaintenanceOutlookPanel key={record.id} record={record} />}
          <dl className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            {fields.map(([key, value]) => (
              <div
                key={key}
                className={
                  key === "notes" || key === "summary"
                    ? "sm:col-span-2"
                    : undefined
                }
              >
                <dt className="mb-1 text-xs text-[var(--color-muted-foreground)]">
                  {t(fleetKey(`field.${key}`), {
                    unit: t(
                      fleetKey(
                        `unit.${key === "litres" ? settings.volumeUnit : settings.distanceUnit}`,
                      ),
                    ),
                  })}
                </dt>
                <dd className="whitespace-pre-wrap break-words text-sm">
                  <FieldValue column={detect(key)} value={value} />
                </dd>
              </div>
            ))}
          </dl>
          {resource === "inspections" && (
            <div className="space-y-2">
              {(record.items as InspectionItem[]).map((item, index) => (
                <div
                  key={index}
                  className="flex flex-wrap items-center justify-between gap-3 rounded-lg border border-[var(--color-border)] p-3"
                >
                  <div>
                    <p className="text-sm font-medium">{item.label}</p>
                    {item.notes && (
                      <p className="mt-1 text-xs text-[var(--color-muted-foreground)]">
                        {item.notes}
                      </p>
                    )}
                  </div>
                  <StatusBadge value={item.result} />
                </div>
              ))}
              {record.workOrderId ? (
                <Button asChild variant="outline">
                  <Link to="/fleet/work-orders">{t("work-orders.title")}</Link>
                </Button>
              ) : null}
            </div>
          )}
          <div className="flex flex-wrap gap-2 border-t border-[var(--color-border)] pt-4">
            {resource === "work-orders" && typeof record.vehicleId === "string" && can("Maintain") &&
              (record.status === "open" || record.status === "in-progress") && (
                <Button asChild variant="outline">
                  <Link to={`/fleet/vehicles/${record.vehicleId}?${new URLSearchParams({ tab: "tires", workOrderId: record.id })}`}>
                    {t("vehicle.workOrderTires")}
                  </Link>
                </Button>
              )}
            {actions}
          </div>
        </div>
      </DialogContent>
    </Dialog>
  );
}
function MovementDialog({
  record,
  onClose,
}: {
  record: FleetRecord;
  onClose: () => void;
}) {
  const { t } = useTranslation("fleet");
  const { tenant } = useFleet();
  const format = useFleetFormat();
  const [page, setPage] = useState(1);
  const query = useQuery({
    queryKey: ["fleet", tenant, "movements", record.id, page],
    queryFn: () => fleetMovements(record.id, page),
  });
  return (
    <Dialog
      open
      onOpenChange={(open) => {
        if (!open) onClose();
      }}
    >
      <DialogContent className="max-h-[calc(100dvh-2rem)] overflow-y-auto sm:max-w-2xl">
        <DialogHeader>
          <DialogTitle>{t("action.movements")}</DialogTitle>
          <DialogDescription>{String(record.name)}</DialogDescription>
        </DialogHeader>
        <div className="fleet-form-body space-y-4">
          {query.isPending ? (
            <FleetLoading />
          ) : query.isError ? (
            <FleetError
              error={query.error}
              retry={() => void query.refetch()}
            />
          ) : query.data.items.length ? (
            <>
              {query.data.items.map((item) => (
                <div
                  key={item.id}
                  className="flex items-center justify-between gap-4 border-b border-[var(--color-border)] pb-3"
                >
                  <div>
                    <p className="text-sm font-medium">
                      <ValueLabel value={item.type} /> ·{" "}
                      {format.number(item.quantity)}
                    </p>
                    <p className="mt-1 text-xs text-[var(--color-muted-foreground)]">
                      {item.reason}
                    </p>
                  </div>
                  <p className="text-xs text-[var(--color-muted-foreground)]">
                    {format.date(item.createdOnUtc, true)}
                  </p>
                </div>
              ))}
              <FleetPager
                page={page}
                total={query.data.totalCount}
                pageSize={20}
                onPage={setPage}
              />
            </>
          ) : (
            <FleetEmpty />
          )}
        </div>
      </DialogContent>
    </Dialog>
  );
}
