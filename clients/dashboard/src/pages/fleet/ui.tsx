import { useDeferredValue, useRef, useState, type ReactNode } from "react";
import { Link } from "react-router-dom";
import { useQuery } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import {
  AlertCircle,
  ArrowRight,
  Check,
  ChevronLeft,
  ChevronRight,
  LoaderCircle,
  LockKeyhole,
  Search,
  X,
} from "lucide-react";
import { useAuth } from "@/auth/use-auth";
import {
  fleetList,
  fleetSettings,
  fleetVehicle,
  fleetUnits,
  type FleetRecord,
} from "@/api/fleet";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Field } from "@/components/list/field";
import { Skeleton } from "@/components/ui/skeleton";
import { cn } from "@/lib/cn";
import {
  fleetKey,
  type ColumnSpec,
  type FieldSpec,
  type FleetKey,
  type FormValues,
} from "./model";
import { FleetContext, useFleet } from "./context";
import { useFleetError, useFleetFormat } from "./hooks";
import "./fleet.css";

export function FleetProvider({ children }: { children: ReactNode }) {
  const { user, permissionsHydrated, impersonation } = useAuth();
  const { t } = useTranslation("fleet");
  const can = (permission: string) =>
    Boolean(user?.permissions.includes(`Permissions.Fleet.${permission}`));
  const tenant = user?.tenant ?? "";
  const settings = useQuery({
    queryKey: ["fleet", tenant, "settings", user?.id, impersonation?.actorUserId],
    queryFn: fleetSettings,
    enabled: can("View"),
    staleTime: 60_000,
  });
  if (!permissionsHydrated) return <FleetLoading />;
  if (!can("View"))
    return (
      <div className="fleet-empty">
        <LockKeyhole aria-hidden />
        <h1>{t("common.permissionTitle")}</h1>
        <p>{t("common.permissionBody")}</p>
      </div>
    );
  if (settings.isPending) return <FleetLoading />;
  if (settings.isError)
    return (
      <FleetError
        error={settings.error}
        retry={() => void settings.refetch()}
      />
    );
  return (
    <FleetContext.Provider value={{ settings: settings.data, tenant, can }}>
      <div className="fleet-workspace">{children}</div>
    </FleetContext.Provider>
  );
}
export function FleetLoading() {
  const { t } = useTranslation("fleet");
  return (
    <div className="space-y-5" role="status" aria-busy="true">
      <span className="sr-only">{t("common.loading")}</span>
      <Skeleton className="h-12 w-64" />
      <div className="grid grid-cols-2 gap-4 lg:grid-cols-4">
        {[1, 2, 3, 4].map((n) => (
          <Skeleton key={n} className="h-28 rounded-xl" />
        ))}
      </div>
      <Skeleton className="h-64 rounded-xl" />
    </div>
  );
}
export function FleetError({
  error,
  retry,
}: {
  error: unknown;
  retry?: () => void;
}) {
  const { t } = useTranslation("fleet");
  const describe = useFleetError();
  return (
    <div className="fleet-error" role="alert">
      <AlertCircle className="size-5 shrink-0" aria-hidden />
      <div className="min-w-0 flex-1">
        <p className="font-semibold">{t("common.errorTitle")}</p>
        <p className="mt-1 text-sm">
          {typeof error === "string" ? error : describe(error)}
        </p>
      </div>
      {retry && (
        <Button variant="outline" size="sm" onClick={retry}>
          {t("common.retry")}
        </Button>
      )}
    </div>
  );
}
export function FleetEmpty({
  filtered = false,
  children,
}: {
  filtered?: boolean;
  children?: ReactNode;
}) {
  const { t } = useTranslation("fleet");
  return (
    <div className="fleet-empty">
      <Search className="size-8" aria-hidden />
      <h2>{t(filtered ? "common.noMatches" : "common.empty")}</h2>
      <p>{t(filtered ? "common.noMatchesBody" : "common.emptyBody")}</p>
      {children}
    </div>
  );
}
export function ValueLabel({ value }: { value: unknown }) {
  const { t, i18n } = useTranslation("fleet");
  if (value === null || value === undefined || value === "")
    return (
      <span className="text-[var(--color-muted-foreground)]">
        {t("common.none")}
      </span>
    );
  const key = `value.${String(value)}`;
  return (
    <>{i18n.exists(key, { ns: "fleet" }) ? t(fleetKey(key)) : String(value)}</>
  );
}
export function StatusBadge({ value }: { value: unknown }) {
  const text = String(value ?? "");
  const tone = ["ready", "pass", "completed", "approved", "active"].includes(
    text,
  )
    ? "success"
    : ["fail", "critical", "out-of-service", "cancelled", "retired", "expired"].includes(
          text,
        )
      ? "danger"
      : ["pending-approval", "maintenance", "high", "open", "expiring", "due"].includes(text)
        ? "warning"
        : "info";
  return (
    <span className={`fleet-badge fleet-badge-${tone}`}>
      <span aria-hidden className="size-1.5 rounded-full bg-current" />
      <ValueLabel value={value} />
    </span>
  );
}
export function VehicleLink({ id }: { id: string }) {
  const { tenant } = useFleet();
  const { t } = useTranslation("fleet");
  const { user, impersonation } = useAuth();
  const vehicle = useQuery({
    queryKey: ["fleet", tenant, "vehicle", id, user?.id, impersonation?.actorUserId],
    queryFn: () => fleetVehicle(id),
    staleTime: 60_000,
  });
  return (
    <Link
      className="fleet-link"
      to={`/fleet/vehicles/${id}`}
      title={t("common.view")}
    >
      {vehicle.data
        ? `${vehicle.data.code} · ${vehicle.data.registration}`
        : vehicle.isPending
          ? t("common.loading")
          : id.slice(0, 8)}
    </Link>
  );
}
export function FieldValue({
  value,
  column,
}: {
  value: unknown;
  column: ColumnSpec;
}) {
  const { t } = useTranslation("fleet");
  const format = useFleetFormat();
  if (column.reasons && Array.isArray(value))
    return value.length ? <span className="text-xs">{value.map(item => t(fleetKey(`reason.${String(item)}`))).join(" · ")}</span> : <>{t("common.none")}</>;
  if (value === null || value === undefined || value === "")
    return (
      <span className="text-[var(--color-muted-foreground)]">
        {t("common.none")}
      </span>
    );
  switch (column.type) {
    case "status":
      return <StatusBadge value={value} />;
    case "enum":
      return <ValueLabel value={value} />;
    case "boolean":
      return column.name === "active" ? (
        <ValueLabel value={value ? "active" : "inactive"} />
      ) : (
        <>{t(value ? "common.yes" : "common.no")}</>
      );
    case "date":
      return <>{format.date(value)}</>;
    case "datetime":
      return <>{format.date(value, true)}</>;
    case "money":
      return <bdi className="tabular-nums">{format.money(Number(value))}</bdi>;
    case "distance":
      return (
        <bdi className="tabular-nums">{format.distance(Number(value))}</bdi>
      );
    case "volume":
      return <bdi className="tabular-nums">{format.volume(Number(value))}</bdi>;
    case "vehicle":
      return <VehicleLink id={String(value)} />;
    default:
      return (
        <bdi>
          {typeof value === "number" && column.name !== "year"
            ? format.number(value)
            : String(value)}
        </bdi>
      );
  }
}
export function FleetTable({
  rows,
  columns,
  caption,
  actions,
  onOpen,
}: {
  rows: FleetRecord[];
  columns: ColumnSpec[];
  caption: string;
  actions?: (row: FleetRecord) => ReactNode;
  onOpen?: (row: FleetRecord) => void;
}) {
  const { t } = useTranslation("fleet");
  const { settings } = useFleet();
  const label = (name: string) =>
    t(fleetKey(`field.${name}`), {
      unit:
        name === "litres"
          ? t(fleetKey(`unit.${settings.volumeUnit}`))
          : t(fleetKey(`unit.${settings.distanceUnit}`)),
    });
  return (
    <div className="fleet-table-wrap" role="region" aria-label={caption}>
      <table className="fleet-table">
        <caption className="sr-only">{caption}</caption>
        <thead>
          <tr>
            {columns.map((col) => (
              <th key={col.name} scope="col">
                {label(col.name)}
              </th>
            ))}
            {actions && <th scope="col">{t("common.actions")}</th>}
          </tr>
        </thead>
        <tbody>
          {rows.map((row) => (
            <tr key={row.id}>
              {columns.map((col, index) => (
                <td key={col.name} data-label={label(col.name)}>
                  <div className="min-w-0">
                    {index === 0 && onOpen && col.type !== "vehicle" ? (
                      <button
                        type="button"
                        className="fleet-link text-start font-semibold"
                        onClick={() => onOpen(row)}
                      >
                        <FieldValue value={row[col.name]} column={col} />
                      </button>
                    ) : (
                      <FieldValue value={row[col.name]} column={col} />
                    )}
                    {col.secondary &&
                      row[col.secondary] !== null &&
                      row[col.secondary] !== undefined && (
                        <div className="mt-1 truncate text-xs text-[var(--color-muted-foreground)]">
                          {String(row[col.secondary])}
                        </div>
                      )}
                  </div>
                </td>
              ))}
              {actions && (
                <td data-label={t("common.actions")}>
                  <div className="flex flex-wrap items-center gap-1.5">
                    {actions(row)}
                  </div>
                </td>
              )}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
export function FleetPager({
  page,
  total,
  pageSize,
  onPage,
}: {
  page: number;
  total: number;
  pageSize: number;
  onPage: (page: number) => void;
}) {
  const { t } = useTranslation("fleet");
  const pages = Math.max(1, Math.ceil(total / pageSize));
  return (
    <div className="flex flex-wrap items-center justify-between gap-3 pt-2">
      <p className="text-xs text-[var(--color-muted-foreground)]">
        {t("common.page", { page, pages, count: total })}
      </p>
      <div className="flex gap-2">
        <Button
          variant="outline"
          size="sm"
          disabled={page <= 1}
          onClick={() => onPage(page - 1)}
        >
          <ChevronLeft className="size-4 rtl:rotate-180" />
          {t("common.previous")}
        </Button>
        <Button
          variant="outline"
          size="sm"
          disabled={page >= pages}
          onClick={() => onPage(page + 1)}
        >
          {t("common.next")}
          <ChevronRight className="size-4 rtl:rotate-180" />
        </Button>
      </div>
    </div>
  );
}

function LookupField({
  id,
  field,
  value,
  onChange,
  disabled,
  permission,
}: {
  id: string;
  field: FieldSpec;
  value: string;
  onChange: (value: string) => void;
  disabled?: boolean;
  permission: string;
}) {
  const { tenant } = useFleet();
  const { t, i18n } = useTranslation("fleet");
  const { user, impersonation } = useAuth();
  const triggerRef = useRef<HTMLButtonElement>(null);
  const [search, setSearch] = useState("");
  const [open, setOpen] = useState(false);
  const [selected, setSelected] = useState<{
    value: string;
    label: string;
  } | null>(null);
  const deferred = useDeferredValue(search);
  const results = useQuery({
    queryKey: [
      "fleet",
      tenant,
      "lookup",
      field.type,
      permission,
      i18n.language,
      field.type === "organization" ? "" : deferred,
      user?.id,
      impersonation?.actorUserId,
    ],
    enabled: open,
    queryFn: async () => {
      if (field.type === "organization") {
        const data = await fleetUnits(permission);
        return data.map((unit) => ({
          value: unit.id,
          label:
            i18n.language.startsWith("ar") && unit.arabicName
              ? unit.arabicName
              : unit.name,
        }));
      }
      if (field.type === "work-order") {
        const data = await fleetList("work-orders", {
          status: "active",
          page: 1,
          pageSize: 50,
          search: deferred,
          permission: `Permissions.Fleet.${permission}`,
        });
        return data.items
          .filter((order) => ["open", "in-progress"].includes(order.status))
          .map((order) => ({
            value: order.id,
            label: `${order.reference} · ${order.title}`,
          }));
      }
      if (field.type === "part") {
        const data = await fleetList("parts", { page: 1, pageSize: 50, search: deferred,
          permission: `Permissions.Fleet.${permission}` });
        return data.items.map(part => ({ value: part.id, label: `${part.sku} · ${part.name}` }));
      }
      if (field.type === "driver") {
        const data = await fleetList("drivers", {
          status: "active",
          page: 1,
          pageSize: 50,
          search: deferred,
          permission: `Permissions.Fleet.${permission}`,
        });
        return data.items
          .filter((driver) => driver.active)
          .map((driver) => ({
            value: driver.id,
            label: `${driver.name} · ${driver.licenseNumber}`,
          }));
      }
      const data = await fleetList("vehicles", {
        page: 1,
        pageSize: 50,
        search: deferred,
        permission: `Permissions.Fleet.${permission}`,
      });
      return data.items.map((vehicle) => ({
        value: vehicle.id,
        label: `${vehicle.code} · ${vehicle.registration} · ${vehicle.make} ${vehicle.model}`,
      }));
    },
    staleTime: 15_000,
  });
  const options =
    field.type === "organization"
      ? results.data?.filter((option) =>
          option.label
            .toLocaleLowerCase()
            .includes(deferred.toLocaleLowerCase()),
        )
      : results.data;
  const selectedVehicle = useQuery({
    queryKey: ["fleet", tenant, "vehicle", value, user?.id, impersonation?.actorUserId],
    queryFn: () => fleetVehicle(value),
    enabled: Boolean(value) && field.type === "vehicle" && !selected,
    staleTime: 60_000,
  });
  const label =
    selected?.value === value
      ? selected.label
      : selectedVehicle.data
        ? `${selectedVehicle.data.code} · ${selectedVehicle.data.registration}`
        : value
          ? t("common.selected")
          : t("common.selectSearch");
  return (
    <div className="relative min-w-0">
      <div className="flex min-w-0 gap-1">
        <Button
          ref={triggerRef}
          id={id}
          type="button"
          disabled={disabled}
          variant="outline"
          className="min-w-0 flex-1 justify-between overflow-hidden text-start font-normal"
          aria-expanded={open}
          aria-controls={open ? `${id}-options` : undefined}
          onClick={() => setOpen(!open)}
        >
          <span className="truncate">{label}</span>
          <Search className="size-4 shrink-0" />
        </Button>
        {value && !field.required && (
          <Button
            type="button"
            variant="ghost"
            size="icon-sm"
            disabled={disabled}
            aria-label={t("common.clear")}
            onClick={() => {
              // The clear button disappears when the value becomes empty.
              // Move focus before that happens, so keyboard users keep their place.
              triggerRef.current?.focus();
              onChange("");
              setSelected(null);
              setOpen(false);
            }}
          >
            <X className="size-4" />
          </Button>
        )}
      </div>
      {open && (
        <div
          id={`${id}-options`}
          className="mt-2 rounded-lg border border-[var(--color-border)] bg-[var(--color-card)] p-2 shadow-sm"
        >
          <Input
            autoFocus
            aria-label={t("common.search")}
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder={t("common.search")}
          />
          {results.isPending && (
            <p className="py-3 text-sm">{t("common.loading")}</p>
          )}
          {results.isError && (
            <FleetError
              error={results.error}
              retry={() => void results.refetch()}
            />
          )}
          <ul className="mt-1 max-h-44 overflow-y-auto">
            {options?.map((option) => (
              <li key={option.value}>
                <button
                  type="button"
                  className="flex w-full min-w-0 items-center gap-2 rounded-md p-2 text-start text-sm hover:bg-[var(--color-accent)] focus-visible:outline-2 focus-visible:outline-offset-[-2px] focus-visible:outline-[var(--color-ring)]"
                  aria-pressed={option.value === value}
                  disabled={disabled}
                  onClick={() => {
                    // The option list unmounts on selection. Return focus to
                    // the persistent trigger before removing the focused button.
                    triggerRef.current?.focus();
                    onChange(option.value);
                    setSelected(option);
                    setOpen(false);
                  }}
                >
                  <span className="min-w-0 flex-1 [overflow-wrap:anywhere]">{option.label}</span>
                  {option.value === value && <Check className="size-4 shrink-0" aria-hidden />}
                </button>
              </li>
            ))}
          </ul>
          {options?.length === 0 && (
            <p className="py-3 text-sm text-[var(--color-muted-foreground)]">
              {t("common.noMatches")}
            </p>
          )}
        </div>
      )}
    </div>
  );
}
export function FleetFields({
  fields,
  values,
  onChange,
  disabled = false,
  scopePermission = "Manage",
}: {
  fields: FieldSpec[];
  values: FormValues;
  onChange: (key: string, value: string | boolean) => void;
  disabled?: boolean;
  scopePermission?: string;
}) {
  const { t } = useTranslation("fleet");
  const { settings } = useFleet();
  return (
    <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
      {fields.map((field) => {
        const id = `fleet-${field.name}`;
        const label = t(fleetKey(`field.${field.name}`), {
          unit: t(
            fleetKey(
              `unit.${field.name === "litres" ? settings.volumeUnit : settings.distanceUnit}`,
            ),
          ),
        });
        const value = values[field.name] ?? "";
        if (field.type === "checkbox")
          return (
            <label key={id} htmlFor={id} className="fleet-check">
              <input
                id={id}
                type="checkbox"
                checked={Boolean(value)}
                disabled={disabled}
                onChange={(e) => onChange(field.name, e.target.checked)}
              />
              <span>
                {label}
                {field.hint && (
                  <span className="mt-1 block text-xs font-normal text-[var(--color-muted-foreground)]">
                    {t(field.hint)}
                  </span>
                )}
              </span>
            </label>
          );
        return (
          <div
            key={id}
            className={field.type === "textarea" ? "sm:col-span-2" : undefined}
          >
            <Field
              id={id}
              label={label}
              required={field.required}
              hint={field.hint ? t(field.hint) : undefined}
            >
              {["vehicle", "driver", "organization", "work-order", "part"].includes(
                field.type ?? "",
              ) ? (
                <LookupField
                  permission={scopePermission}
                  disabled={disabled || field.readOnly}
                  id={id}
                  field={field}
                  value={String(value)}
                  onChange={(v) => onChange(field.name, v)}
                />
              ) : field.type === "select" ? (
                <select
                  id={id}
                  className="fleet-input"
                  required={field.required}
                  disabled={disabled || field.readOnly}
                  value={String(value)}
                  onChange={(e) => onChange(field.name, e.target.value)}
                >
                  {!field.default && (
                    <option value="">{t("common.select")}</option>
                  )}
                  {field.options?.map((option) => (
                    <option key={option} value={option}>
                      {t(fleetKey(`value.${option}`))}
                    </option>
                  ))}
                </select>
              ) : field.type === "textarea" ? (
                <textarea
                  id={id}
                  rows={3}
                  className="fleet-input h-auto"
                  maxLength={4000}
                  disabled={disabled}
                  readOnly={field.readOnly}
                  value={String(value)}
                  onChange={(e) => onChange(field.name, e.target.value)}
                />
              ) : (
                <Input
                  id={id}
                  type={field.type ?? "text"}
                  required={field.required}
                  min={field.min}
                  max={field.max}
                  step={
                    field.type === "number"
                      ? ["year", "seats", "dueSoonDays", "intervalDays"].includes(field.name)
                        ? "1"
                        : "any"
                      : undefined
                  }
                  maxLength={field.type === "number" ? undefined : 500}
                  disabled={disabled}
                  readOnly={field.readOnly}
                  value={String(value)}
                  onChange={(e) => onChange(field.name, e.target.value)}
                />
              )}
            </Field>
          </div>
        );
      })}
    </div>
  );
}
export function Metric({
  title,
  value,
  detail,
  to,
}: {
  title: string;
  value: ReactNode;
  detail?: string;
  to?: string;
}) {
  const content = (
    <>
      <div className="flex items-start justify-between gap-2">
        <p className="text-xs font-medium text-[var(--color-muted-foreground)]">
          {title}
        </p>
        {to && (
          <ArrowRight
            aria-hidden
            className="size-3.5 text-[var(--color-muted-foreground)] rtl:rotate-180"
          />
        )}
      </div>
      <p className="mt-3 text-2xl font-semibold tracking-tight tabular-nums sm:text-3xl">
        {value}
      </p>
      {detail && (
        <p className="mt-2 text-xs text-[var(--color-muted-foreground)]">
          {detail}
        </p>
      )}
    </>
  );
  return to ? (
    <Link
      className="fleet-metric transition-colors hover:border-[var(--color-primary)]"
      to={to}
    >
      {content}
    </Link>
  ) : (
    <div className="fleet-metric">{content}</div>
  );
}
export function SavingButton({
  pending,
  label,
  disabled = false,
}: {
  pending: boolean;
  label?: FleetKey;
  disabled?: boolean;
}) {
  const { t } = useTranslation("fleet");
  return (
    <Button type="submit" disabled={pending || disabled}>
      {pending && <LoaderCircle className="size-4 animate-spin" />}
      {t(pending ? "common.saving" : (label ?? "common.save"))}
    </Button>
  );
}
export function FleetSection({
  title,
  children,
  className,
}: {
  title?: string;
  children: ReactNode;
  className?: string;
}) {
  return (
    <section className={cn("fleet-section", className)}>
      {title && <h2 className="mb-4 text-base font-semibold">{title}</h2>}
      {children}
    </section>
  );
}
