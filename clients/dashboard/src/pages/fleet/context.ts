import { createContext, useContext } from "react";
import type { FleetSettings } from "@/api/fleet";
export const FleetContext = createContext<{
  settings: FleetSettings;
  tenant: string;
  // Only a qualified host may advertise this. No current provider sets it.
  tripRoutePreview?: true;
  can: (permission: string) => boolean;
} | null>(null);
export function useFleet() {
  const value = useContext(FleetContext);
  if (!value) throw new Error("FleetProvider is required");
  return value;
}
