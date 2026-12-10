import { Activity, BatteryCharging, CalendarClock, CarFront, ChartNoAxesCombined, ClipboardCheck, FolderOpen, FolderTree, Fuel, HeartPulse, KeyRound, Layers, LayoutDashboard, MessageCircle, Package, Route, ScrollText, Settings, ShieldCheck, Ticket, Trash2, Users, UsersRound, Wifi, Wrench } from "lucide-react";
import type { ParseKeys } from "i18next";
import { ALL_TRASH_PERMISSIONS } from "@/lib/trash-permissions";

export type NavSpec = {
  to: string;
  /** `common` namespace key resolved at render time (labels localize live). */
  labelKey: ParseKeys<"common">;
  icon: React.ComponentType<{ className?: string }>;
  /**
   * Permission required to see this item. Items without a `perm` are visible to
   * every authenticated tenant user; gated items are hidden when the current
   * user (or impersonated user) lacks the permission, so they never land on a
   * page the API will reject with 403.
   */
  perm?: string;
  /**
   * Visible only if the user holds *at least one* of these permissions. Use for
   * an item that fronts several independently-gated sub-views (e.g. Trash, whose
   * tabs each require a different permission) — the entry should show as long as
   * the user can reach any one of them. Combined with `perm` via AND.
   */
  anyPerm?: readonly string[];
};

export type NavSection = {
  id: string;
  /** `common` namespace key resolved at render time. */
  captionKey: ParseKeys<"common">;
  /** Section-level icon used as a fallback when the sidebar is
   *  collapsed and the section is rendered as a stack of item icons. */
  icon: React.ComponentType<{ className?: string }>;
  items: NavSpec[];
};

// Top-level items live OUTSIDE any section. Overview opens the app;
// Settings is account-scoped and lives at the very bottom.
export const topNavTop: NavSpec[] = [
  { to: "/", labelKey: "nav.overview", icon: LayoutDashboard },
  // Each gate mirrors the permission the page's primary list endpoint enforces
  // server-side (Chat → channels list, Files → /files/mine). Same convention
  // as trash-permissions.ts: if the endpoint's permission changes, mirror it.
  { to: "/chat", labelKey: "nav.chat", icon: MessageCircle, perm: "Permissions.Chat.Channels.View" },
  { to: "/files", labelKey: "nav.myFiles", icon: FolderOpen, perm: "Permissions.Files.Upload" },
];

export const topNavBottom: NavSpec[] = [
  { to: "/settings", labelKey: "nav.settings", icon: Settings },
];

// Section accordion. Single-select — only one section open at a time.
export const sections: NavSection[] = [
  { id: "fleet", captionKey: "nav.fleet", icon: CarFront, items: [
    { to: "/fleet/vehicles", labelKey: "nav.fleetVehicles", icon: CarFront, perm: "Permissions.Fleet.View" },
    { to: "/fleet/drivers", labelKey: "nav.fleetDrivers", icon: UsersRound, perm: "Permissions.Fleet.View" },
    { to: "/fleet/trips", labelKey: "nav.fleetTrips", icon: Route, perm: "Permissions.Fleet.View" },
    { to: "/fleet/assignments", labelKey: "nav.fleetAssignments", icon: KeyRound, perm: "Permissions.Fleet.View" },
  ] },
  { id: "care", captionKey: "nav.fleetCare", icon: Wrench, items: [
    { to: "/fleet/work-orders", labelKey: "nav.fleetMaintenance", icon: Wrench, perm: "Permissions.Fleet.View" },
    { to: "/fleet/service-plans", labelKey: "nav.fleetService", icon: CalendarClock, perm: "Permissions.Fleet.View" },
    { to: "/fleet/maintenance-rules", labelKey: "nav.fleetRecurring", icon: CalendarClock, perm: "Permissions.Fleet.View" },
    { to: "/fleet/inspections", labelKey: "nav.fleetInspections", icon: ClipboardCheck, perm: "Permissions.Fleet.View" },
    { to: "/fleet/fuel-entries", labelKey: "nav.fleetFuel", icon: Fuel, perm: "Permissions.Fleet.View" },
    { to: "/fleet/charging", labelKey: "nav.fleetCharging", icon: BatteryCharging, perm: "Permissions.Fleet.View" },
    { to: "/fleet/parts", labelKey: "nav.fleetParts", icon: Package, perm: "Permissions.Fleet.View" },
    { to: "/fleet/warranties", labelKey: "nav.fleetWarranties", icon: ShieldCheck, perm: "Permissions.Fleet.View" },
    { to: "/fleet/expenses", labelKey: "nav.fleetExpenses", icon: ScrollText, perm: "Permissions.Fleet.View" },
  ] },
  { id: "insights", captionKey: "nav.fleetInsights", icon: ChartNoAxesCombined, items: [
    { to: "/fleet/reports", labelKey: "nav.fleetReports", icon: ChartNoAxesCombined, perm: "Permissions.Fleet.View" },
    { to: "/fleet/activity", labelKey: "nav.fleetActivity", icon: Activity, perm: "Permissions.Fleet.View" },
    { to: "/fleet/settings", labelKey: "nav.fleetSettings", icon: Settings, perm: "Permissions.Fleet.View" },
    { to: "/fleet/setup", labelKey: "nav.fleetSetup", icon: ClipboardCheck, perm: "Permissions.Fleet.View", anyPerm: ["Permissions.Fleet.Manage", "Permissions.Fleet.Settings"] },
  ] },
  { id: "organizations", captionKey: "nav.organizations", icon: FolderTree, items: [
    { to: "/organizations", labelKey: "nav.structure", icon: FolderTree, perm: "Permissions.Organizations.View" },
    { to: "/organizations/types", labelKey: "nav.unitTypes", icon: Layers, perm: "Permissions.Organizations.View" },
  ] },
  { id: "helpdesk", captionKey: "nav.section.helpdesk", icon: Ticket, items: [
    { to: "/tickets", labelKey: "nav.tickets", icon: Ticket, perm: "Permissions.Tickets.View" },
  ] },
  { id: "identity", captionKey: "nav.section.identity", icon: Users, items: [
    { to: "/identity/users", labelKey: "nav.users", icon: Users, perm: "Permissions.Users.Update" },
    { to: "/identity/roles", labelKey: "nav.roles", icon: ShieldCheck, perm: "Permissions.Roles.Update" },
    { to: "/identity/groups", labelKey: "nav.groups", icon: UsersRound, perm: "Permissions.Groups.Update" },
  ] },
  { id: "system", captionKey: "nav.section.system", icon: HeartPulse, items: [
    { to: "/system/health", labelKey: "nav.health", icon: HeartPulse },
    { to: "/system/audits", labelKey: "nav.audits", icon: ScrollText, perm: "Permissions.AuditTrails.View" },
    { to: "/system/sessions", labelKey: "nav.sessions", icon: Wifi, perm: "Permissions.Sessions.ViewAll" },
    { to: "/system/trash", labelKey: "nav.trash", icon: Trash2, anyPerm: ALL_TRASH_PERMISSIONS },
  ] },
];

/** True when the user satisfies the item's gates: the single `perm` (if any)
 *  AND at least one of `anyPerm` (if any). Ungated items are always visible. */
function isNavItemVisible(item: NavSpec, permissions: readonly string[]): boolean {
  if (item.perm && !permissions.includes(item.perm)) return false;
  if (item.anyPerm && !item.anyPerm.some((p) => permissions.includes(p))) return false;
  return true;
}

/** Drop items the user can't access, then drop any section left empty. */
export function visibleSections(permissions: readonly string[]): NavSection[] {
  return sections
    .map((s) => ({ ...s, items: s.items.filter((i) => isNavItemVisible(i, permissions)) }))
    .filter((s) => s.items.length > 0);
}

/** Filter a flat nav list (top/bottom) by permission. */
export function visibleItems(items: NavSpec[], permissions: readonly string[]): NavSpec[] {
  return items.filter((i) => isNavItemVisible(i, permissions));
}

/** Find the section whose items contain the given path (best prefix match). */
export function findSectionForPath(pathname: string): string | null {
  let bestId: string | null = null;
  let bestLen = 0;
  for (const s of sections) {
    for (const item of s.items) {
      if (
        (item.to === "/" && pathname === "/") ||
        (item.to !== "/" && pathname.startsWith(item.to))
      ) {
        if (item.to.length > bestLen) {
          bestLen = item.to.length;
          bestId = s.id;
        }
      }
    }
  }
  return bestId;
}
