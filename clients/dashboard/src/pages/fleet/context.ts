import { createContext, useContext } from "react";
import type { FleetSettings } from "@/api/fleet";
export const FleetContext = createContext<{
  settings: FleetSettings;
  tenant: string;
  can: (permission: string) => boolean;
} | null>(null);
export function useFleet() {
  const value = useContext(FleetContext);
  if (!value) throw new Error("FleetProvider is required");
  return value;
}
