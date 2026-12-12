using GhaylFleet.Framework.Shared.Constants;

namespace GhaylFleet.Modules.Fleet.Contracts;

public static class FleetPermissions
{
    public const string View = "Permissions.Fleet.View";
    public const string Manage = "Permissions.Fleet.Manage";
    public const string Dispatch = "Permissions.Fleet.Dispatch";
    public const string Maintain = "Permissions.Fleet.Maintain";
    public const string Approve = "Permissions.Fleet.Approve";
    public const string Settings = "Permissions.Fleet.Settings";
    public static IReadOnlyList<GhaylPermission> All { get; } =
    [
        new("View fleet operations", "View", "Fleet"),
        new("Manage vehicles, drivers and assignments", "Manage", "Fleet"),
        new("Plan and dispatch trips", "Dispatch", "Fleet"),
        new("Inspect and maintain vehicles and inventory", "Maintain", "Fleet"),
        new("Approve transport requests", "Approve", "Fleet"),
        new("Configure fleet workspace", "Settings", "Fleet"),
    ];
}
