import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { Link } from "react-router-dom";
import { useTranslation } from "react-i18next";
import { fleetVehicle } from "@/api/fleet";
import { fleetMountedTires, fleetTireHistory, type FleetTire } from "@/api/fleet-tires";
import { useAuth } from "@/auth/use-auth";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { useFleet } from "./context";
import { useFleetFormat } from "./hooks";
import { tireCopy, type TireCopy } from "./tire-copy";
import { RegisterTireDialog, TireFitmentDialog, TireLookup, type TireFitmentAction } from "./tire-actions";
import { FleetError, FleetFields, FleetLoading, FleetPager } from "./ui";

type TirePanelProps = { vehicleId?: string; workOrderId?: string };

export function TirePanel(props: TirePanelProps) {
  const { tenant } = useFleet();
  const { user, impersonation } = useAuth();
  const viewer = JSON.stringify([tenant, user?.id ?? null, Boolean(impersonation)]);
  return <TireWorkspace {...props} viewer={viewer} key={JSON.stringify([viewer, props.vehicleId])} />;
}

function TireWorkspace({ vehicleId, workOrderId, viewer }: TirePanelProps & { viewer: string }) {
  const { i18n } = useTranslation();
  const copy = tireCopy(i18n.language);
  const [chosenVehicle, setVehicle] = useState("");
  const [history, setHistory] = useState<FleetTire | null>(null);
  const activeVehicle = vehicleId ?? chosenVehicle;
  return (
    <section className="space-y-4 rounded-xl border p-4" aria-label={copy.title}>
      <h2 className="text-base font-semibold">{copy.title}</h2>
      {!vehicleId && <FleetFields fields={[{ name: "vehicleId", type: "vehicle" }]}
        values={{ vehicleId: chosenVehicle }} scopePermission="View"
        onChange={(_, value) => setVehicle(String(value))} />}
      {activeVehicle ? <VehicleTires key={activeVehicle} copy={copy} viewer={viewer} vehicleId={activeVehicle}
        workOrderId={workOrderId} onHistory={setHistory} /> :
        <p className="text-sm text-muted-foreground">{copy.selectVehicle}</p>}
      <details className="space-y-2 rounded-lg border px-4 py-2">
        <summary className="cursor-pointer text-sm font-medium">{copy.history}</summary>
        <TireLookup copy={copy} viewer={viewer} value={null} onSelect={setHistory} />
      </details>
      {history && <TireHistoryDialog key={history.id} tire={history} viewer={viewer} copy={copy} close={() => setHistory(null)} />}
    </section>
  );
}

function VehicleTires({ copy, viewer, vehicleId, workOrderId, onHistory }: {
  copy: TireCopy;
  viewer: string;
  vehicleId: string;
  workOrderId?: string;
  onHistory: (tire: FleetTire) => void;
}) {
  const { tenant, can } = useFleet();
  const [page, setPage] = useState(1);
  const [registering, setRegistering] = useState(false);
  const [action, setAction] = useState<TireFitmentAction | null>(null);
  const vehicle = useQuery({
    queryKey: ["fleet", tenant, "vehicle", vehicleId, viewer],
    queryFn: () => fleetVehicle(vehicleId),
  });
  const mounted = useQuery({
    queryKey: ["fleet", tenant, "tires", viewer, "mounted", vehicleId, page],
    queryFn: () => fleetMountedTires(vehicleId, page),
  });
  if (vehicle.isPending || mounted.isPending) return <FleetLoading />;
  if (vehicle.isError) return <FleetError error={vehicle.error} retry={() => void vehicle.refetch()} />;
  if (mounted.isError) return <FleetError error={mounted.error} retry={() => void mounted.refetch()} />;

  const { unitId, technicalStatus } = vehicle.data;
  const tires = mounted.data.items;
  const mayMaintain = can("Maintain");
  const mayFit = mayMaintain && technicalStatus !== "retired";
  return (
    <div className="space-y-3">
      {mayFit && <div className="flex flex-wrap gap-2">
        <Button size="sm" variant="outline" onClick={() => setRegistering(true)}>{copy.register}</Button>
        <Button size="sm" onClick={() => setAction({ kind: "install" })}>{copy.install}</Button>
      </div>}
      {tires.length ? (
        <ul className="grid gap-2">
          {tires.map(tire => <li key={tire.id} className="flex flex-wrap items-center justify-between gap-3 rounded-lg border p-3">
            <div className="min-w-0 break-words text-sm">
              <p className="font-semibold"><bdi>{tire.serialNumber}</bdi></p>
              <p><bdi>{tire.activePosition}</bdi> · {copy.revision} {tire.revision}</p>
            </div>
            <div className="flex flex-wrap gap-2">
              <Button variant="outline" size="sm" onClick={() => onHistory(tire)}>{copy.history}</Button>
              {mayFit && tire.unitId === unitId && <>
                <Button variant="outline" size="sm" onClick={() => setAction({ kind: "rotate", tire })}>{copy.rotate}</Button>
                {tires.some(other => other.id !== tire.id && other.unitId === unitId) &&
                  <Button variant="outline" size="sm" onClick={() => setAction({ kind: "swap", tire })}>{copy.swap}</Button>}
              </>}
              {mayMaintain && <Button variant="outline" size="sm" onClick={() => setAction({ kind: "remove", tire })}>{copy.remove}</Button>}
            </div>
          </li>)}
        </ul>
      ) : <p className="text-sm text-muted-foreground">{copy.noMounted}</p>}
      {mounted.data.totalCount > mounted.data.pageSize &&
        <FleetPager page={page} total={mounted.data.totalCount} pageSize={mounted.data.pageSize} onPage={setPage} />}
      {registering && <RegisterTireDialog copy={copy} viewer={viewer} unitId={unitId} onClose={() => setRegistering(false)} />}
      {action && <TireFitmentDialog copy={copy} viewer={viewer} vehicleId={vehicleId} workOrderId={workOrderId} unitId={unitId}
        action={action} mounted={tires} onClose={() => setAction(null)} />}
    </div>
  );
}

function TireHistoryDialog({ tire, viewer, copy, close }: { tire: FleetTire; viewer: string; copy: TireCopy; close: () => void }) {
  const { tenant } = useFleet();
  const format = useFleetFormat();
  const [page, setPage] = useState(1);
  const history = useQuery({
    queryKey: ["fleet", tenant, "tires", viewer, "history", tire.id, page],
    queryFn: () => fleetTireHistory(tire.id, page),
  });
  return (
    <Dialog open onOpenChange={open => { if (!open) close(); }}>
      <DialogContent className="max-h-[calc(100dvh-2rem)] overflow-y-auto sm:max-w-xl">
        <DialogHeader>
          <DialogTitle>{copy.history}</DialogTitle>
          <DialogDescription><bdi>{tire.serialNumber}</bdi></DialogDescription>
        </DialogHeader>
        <div className="space-y-3 px-6 pb-6">
          <dl className="grid grid-cols-[auto_minmax(0,1fr)] gap-x-2 text-sm">
            <dt>{copy.source}</dt>
            <dd className="break-all">
              {tire.stockIssueId ? copy.stock : copy.external} · <bdi>{tire.stockIssueId ?? tire.externalReference}</bdi>
            </dd>
          </dl>
          {history.isPending && <FleetLoading />}
          {history.isError && <FleetError error={history.error} retry={() => void history.refetch()} />}
          {history.data && <>
            {history.data.items.length ? (
              <ul className="space-y-2">
                {history.data.items.map(event => (
                  <li key={event.id} className="space-y-1 rounded-lg border p-3 text-sm">
                    <p className="font-semibold">{copy[event.action]} · {format.date(event.recordedOnUtc, true)}</p>
                    <dl className="grid grid-cols-[auto_minmax(0,1fr)] gap-x-2 gap-y-1">
                      <dt>{copy.previous}</dt><dd><bdi>{event.previousPosition ?? "—"}</bdi></dd>
                      <dt>{copy.next}</dt><dd><bdi>{event.nextPosition ?? "—"}</bdi></dd>
                      <dt>{copy.revision}</dt><dd>{event.tireRevision}</dd>
                      <dt>{copy.vehicle}</dt><dd>
                        <Link className="fleet-link break-all" to={`/fleet/vehicles/${encodeURIComponent(event.vehicleId)}`}>
                          <bdi>{event.vehicleId}</bdi>
                        </Link>
                      </dd>
                      {event.workOrderId && <><dt>{copy.workOrder}</dt><dd className="break-all"><bdi>{event.workOrderId}</bdi></dd></>}
                      {event.recordedBy && <><dt>{copy.recordedBy}</dt><dd className="break-all"><bdi>{event.recordedBy}</bdi></dd></>}
                    </dl>
                  </li>
                ))}
              </ul>
            ) : <p className="text-sm text-muted-foreground">{copy.noHistory}</p>}
            {history.data.totalCount > history.data.pageSize &&
              <FleetPager page={page} total={history.data.totalCount} pageSize={history.data.pageSize} onPage={setPage} />}
          </>}
        </div>
      </DialogContent>
    </Dialog>
  );
}
