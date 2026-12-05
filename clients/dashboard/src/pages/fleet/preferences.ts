/** Browser-only preferences, isolated by authenticated workspace and subject. */
export function fleetPreferenceKey(tenant: string, userId: string | undefined, name: string) {
  return tenant && userId ? `fleet.preference.v1:${encodeURIComponent(tenant)}:${encodeURIComponent(userId)}:${name}` : null;
}
export function readFleetPreference(key: string | null): unknown {
  if (!key) return null;
  try { return JSON.parse(localStorage.getItem(key) ?? "null"); } catch { return null; }
}
export function writeFleetPreference(key: string | null, value: unknown): boolean {
  if (!key) return false;
  try { localStorage.setItem(key, JSON.stringify(value)); return true; } catch { return false; }
}
