import { useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { Download, FileUp, LoaderCircle } from "lucide-react";
import { toast } from "sonner";
import { fleetImport, type FleetImportResult } from "@/api/fleet";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Field } from "@/components/list/field";
import { downloadFile, parseVehicleImport, vehicleCsvTemplate } from "./csv";
import { FleetError } from "./ui";
import { useFleet } from "./context";
import { fleetKey } from "./model";
export function ImportDialog({ onClose }: { onClose: () => void }) {
  const { t } = useTranslation("fleet");
  const { tenant } = useFleet();
  const client = useQueryClient();
  const [rows, setRows] = useState<Record<string, unknown>[]>([]);
  const [result, setResult] = useState<FleetImportResult | null>(null);
  const [error, setError] = useState("");
  const mutation = useMutation({
    mutationFn: (validateOnly: boolean) => fleetImport(rows, validateOnly),
    onSuccess: async (data) => {
      setResult(data);
      if (data.imported) {
        await client.invalidateQueries({ queryKey: ["fleet", tenant] });
        toast.success(t("import.success", { count: data.count }));
        onClose();
      }
    },
  });
  const readFile = async (file?: File) => {
    setRows([]);
    setResult(null);
    setError("");
    mutation.reset();
    if (!file) return;
    if (file.size > 1_048_576) {
      setError(t("import.limit"));
      return;
    }
    try {
      setRows(parseVehicleImport(await file.text()));
    } catch {
      setError(t("import.invalid"));
    }
  };
  return (
    <Dialog
      open
      onOpenChange={(open) => {
        if (!open && !mutation.isPending) onClose();
      }}
    >
      <DialogContent className="max-h-[calc(100dvh-2rem)] overflow-y-auto sm:max-w-3xl">
        <DialogHeader>
          <DialogTitle>{t("import.title")}</DialogTitle>
          <DialogDescription>{t("import.description")}</DialogDescription>
        </DialogHeader>
        <div className="fleet-form-body space-y-4">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <p className="max-w-md text-xs text-[var(--color-muted-foreground)]">
              {t("import.limit")}
            </p>
            <Button
              variant="outline"
              size="sm"
              onClick={() =>
                downloadFile(
                  new Blob(["\uFEFF", vehicleCsvTemplate], {
                    type: "text/csv;charset=utf-8",
                  }),
                  "fleet-vehicles-template.csv",
                )
              }
            >
              <Download className="size-4" />
              {t("import.template")}
            </Button>
          </div>
          <Field id="fleet-import-file" label={t("import.file")}>
            <Input
              id="fleet-import-file"
              type="file"
              accept=".csv,text/csv"
              disabled={mutation.isPending}
              onChange={(e) => void readFile(e.target.files?.[0])}
            />
          </Field>
          {error && <FleetError error={error} />}
          {mutation.isError && <FleetError error={mutation.error} />}
          {rows.length > 0 && (
            <div className="space-y-2">
              <h3 className="text-sm font-semibold">{t("import.preview")}</h3>
              <div className="fleet-table-wrap">
                <table className="fleet-table">
                  <thead>
                    <tr>
                      {["code", "registration", "make", "model", "year"].map(
                        (key) => (
                          <th key={key} scope="col">
                            {t(fleetKey(`field.${key}`))}
                          </th>
                        ),
                      )}
                    </tr>
                  </thead>
                  <tbody>
                    {rows.slice(0, 10).map((row, index) => (
                      <tr key={index}>
                        {["code", "registration", "make", "model", "year"].map(
                          (key) => (
                            <td
                              key={key}
                              data-label={t(fleetKey(`field.${key}`))}
                            >
                              {String(row[key] ?? "")}
                            </td>
                          ),
                        )}
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          )}
          {result?.valid && (
            <p
              role="status"
              className="rounded-lg bg-[var(--color-primary-soft)] p-3 text-sm text-[var(--color-primary)]"
            >
              {t("import.ready", { count: result.count })}
            </p>
          )}
          {result?.errors.length ? (
            <ul
              role="alert"
              className="space-y-2 rounded-lg border border-[var(--color-destructive)] p-3 text-sm text-[var(--color-destructive)]"
            >
              {result.errors.map((item, index) => (
                <li key={index}>
                  <strong>{t("import.row", { row: item.row })}</strong>
                  <span className="ms-2">{item.message}</span>
                </li>
              ))}
            </ul>
          ) : null}
        </div>
        <DialogFooter>
          <Button
            variant="outline"
            onClick={onClose}
            disabled={mutation.isPending}
          >
            {t("common.cancel")}
          </Button>
          <Button
            disabled={!rows.length || mutation.isPending}
            onClick={() => mutation.mutate(!result?.valid)}
          >
            {mutation.isPending ? (
              <LoaderCircle className="size-4 animate-spin" />
            ) : (
              <FileUp className="size-4" />
            )}
            {result?.valid
              ? t("import.confirm", { count: result.count })
              : t("import.review")}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
