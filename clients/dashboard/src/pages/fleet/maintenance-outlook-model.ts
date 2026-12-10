type Source = { id: string; revision: number };
type Trip = Source & {
  startedOnUtc: string | null;
  startKm: number | null;
  completedOnUtc: string | null;
  endKm: number | null;
};
type Maintenance = Source & {
  closedOnUtc: string | null;
  completedKm: number | null;
};
type Rule = {
  ruleId: string;
  ruleRevision: number;
  vehicleId: string;
  vehicleRevision: number;
  enabled: boolean;
  retired: boolean;
  hasActiveWorkOrder: boolean;
  nextDueDate: string | null;
  nextDueOdometerKm: number | null;
  nextDueEngineHours: number | null;
  odometerKm: number;
  engineHours: number;
};
type Projection = {
  firstReadingUtc: string;
  lastReadingUtc: string;
  observedKm: number;
  meanKmPerElapsedDay: number;
  estimatedThresholdUtc: string;
};
export type MaintenanceOutlook = {
  method: string;
  odometerStatus: string;
  aiStatus: string;
  evidence: {
    asOfUtc: string;
    windowStartUtc: string;
    rule: Rule;
    trips: Trip[];
    maintenance: Maintenance[];
  };
  odometerProjection: Projection | null;
};
