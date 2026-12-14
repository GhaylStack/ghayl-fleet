type CostRow = { vehicleId: string; unitId: string | null; totalCost: number };

// Both reports must describe the same authorized set. A change in sort order
// or a corrected registration is harmless. A move between units is not.
export function matchVehicles<T extends CostRow>(previous: readonly T[], current: readonly T[]) {
  if (previous.length !== current.length) return null;
  const earlier = new Map(previous.map(row => [row.vehicleId, row]));
  const pairs = [];
  for (const row of current) {
    const before = earlier.get(row.vehicleId);
    if (!row.vehicleId || !before || before.unitId !== row.unitId) return null;
    earlier.delete(row.vehicleId);
    pairs.push({ row, before, change: difference(row.totalCost, before.totalCost) });
  }
  return pairs.sort((a, b) => Math.abs(b.change) - Math.abs(a.change));
}

export function difference(current: number, previous: number) {
  return Number((current - previous).toFixed(3));
}
