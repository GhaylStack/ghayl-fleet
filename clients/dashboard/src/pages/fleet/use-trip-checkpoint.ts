import { useSyncExternalStore } from "react";
import type { FleetRecord } from "@/api/fleet";
import { decodeJwt } from "@/auth/jwt";
import { tokenStore } from "@/auth/token-store";
import { useAuth } from "@/auth/use-auth";
import { readingKey } from "@/lib/trip-drafts";
import { useFleet } from "./context";

function subscribe(update: () => void) {
  const stop = tokenStore.subscribe(update);
  window.addEventListener("online", update);
  window.addEventListener("offline", update);
  window.addEventListener("storage", update);
  return () => {
    stop();
    window.removeEventListener("online", update);
    window.removeEventListener("offline", update);
    window.removeEventListener("storage", update);
  };
}

export function useTripCheckpoint(record: FleetRecord, action: string, enabled: boolean) {
  const { user, impersonation } = useAuth();
  const { tenant, can } = useFleet();
  const current = () => {
    const claims = decodeJwt(tokenStore.getAccessToken());
    return !!user?.id && !!tenant && can("Dispatch") && tokenStore.getTenant() === tenant &&
      claims?.tenant === tenant && claims.sub === user.id &&
      (claims.act_sub ?? null) === (impersonation?.actorUserId ?? null);
  };
  const connected = useSyncExternalStore(subscribe, () => navigator.onLine);
  const authorized = useSyncExternalStore(subscribe, () => enabled && current());
  const key = authorized && user && !impersonation && record.vehicleId && record.revision
    ? readingKey(tenant, user.id, record.id, action) : null;
  return { key, connected, current, blocked: enabled && (!authorized || !connected) };
}
