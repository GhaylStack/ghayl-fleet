using GhaylFleet.Framework.Core.Context;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Data;
using GhaylFleet.Modules.Fleet.Domain;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Identity.Contracts.Services;
using GhaylFleet.Modules.Organizations.Contracts;
using GhaylFleet.Modules.Organizations.Contracts.Authorization;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed class FleetAccess(FleetDbContext db, ICurrentUser caller, IUserPermissionService permissions,
    IOrganizationParticipants organizations, TimeProvider clock)
{
    internal Guid Actor => caller.GetUserId();
    internal string Tenant => caller.IsAuthenticated() && db.TenantInfo?.Id is { Length: > 0 } id && caller.GetTenant() == id
        ? id : throw new ForbiddenException();

    internal async Task RequireAsync(string permission, CancellationToken ct)
    {
        _ = Tenant;
        if (!await permissions.HasPermissionAsync(Actor.ToString(), permission, ct).ConfigureAwait(false))
            throw new ForbiddenException();
    }

    internal async Task UnitAsync(Guid? unit, string permission, CancellationToken ct)
    {
        await RequireAsync(permission, ct).ConfigureAwait(false);
        if (unit is { } id && (!await organizations.IsActiveUnitAsync(id, ct).ConfigureAwait(false) ||
            !await organizations.HasScopeAsync(Actor, id, permission, ct).ConfigureAwait(false)))
            throw FleetRules.Missing();
    }

    internal async Task<IReadOnlyList<FleetUnitDto>> UnitsAsync(string permission, CancellationToken ct)
    {
        if (permission is not (FleetPermissions.View or FleetPermissions.Manage or FleetPermissions.Dispatch or FleetPermissions.Maintain or FleetPermissions.Approve))
            throw FleetRules.Invalid("Invalid organization lookup permission.");
        await RequireAsync(permission, ct).ConfigureAwait(false);
        return (await organizations.ListActiveUnitsAsync(permission, ct).ConfigureAwait(false))
            .Select(x => new FleetUnitDto(x.Id, x.Name, x.ArabicName)).ToArray();
    }

    internal async Task<IQueryable<T>> ScopeAsync<T>(IQueryable<T> query, string permission, CancellationToken ct) where T : FleetRecord
    {
        await RequireAsync(permission, ct).ConfigureAwait(false);
        if (await AllUnitsAsync(ct).ConfigureAwait(false)) return query;
        var units = await UnitIdsAsync(permission, ct).ConfigureAwait(false);
        return query.Where(x => x.UnitId == null || units.Contains(x.UnitId.Value));
    }

    internal async Task<IQueryable<FleetVehicle>> VehiclesAsync(string permission, CancellationToken ct)
    {
        await RequireAsync(permission, ct).ConfigureAwait(false);
        if (await AllUnitsAsync(ct).ConfigureAwait(false)) return db.Vehicles;
        var units = await UnitIdsAsync(permission, ct).ConfigureAwait(false);
        var now = clock.GetUtcNow();
        var assigned = db.Assignments.Where(x => x.ReturnedOnUtc == null && x.StartUtc <= now && x.EndUtc > now &&
            units.Contains(x.BeneficiaryUnitId)).Select(x => x.VehicleId);
        return db.Vehicles.Where(x => x.UnitId == null || units.Contains(x.UnitId.Value) || assigned.Contains(x.Id));
    }

    internal async Task<IQueryable<T>> VehicleRecordsAsync<T>(IQueryable<T> query, string permission, CancellationToken ct) where T : FleetRecord
    {
        var vehicles = await VehiclesAsync(permission, ct).ConfigureAwait(false);
        var ids = vehicles.Select(x => x.Id);
        return query.Where(x => ids.Contains(EF.Property<Guid>(x, "VehicleId")));
    }

    internal async Task VehiclePeriodAsync(Guid vehicleId, DateTimeOffset start, DateTimeOffset end, string permission, CancellationToken ct)
    {
        var owned = await ScopeAsync(db.Vehicles, permission, ct).ConfigureAwait(false);
        if (await owned.AnyAsync(x => x.Id == vehicleId, ct).ConfigureAwait(false)) return;
        var units = await UnitIdsAsync(permission, ct).ConfigureAwait(false);
        if (!await db.Assignments.AnyAsync(x => x.VehicleId == vehicleId && x.ReturnedOnUtc == null &&
            x.StartUtc <= start && x.EndUtc >= end && units.Contains(x.BeneficiaryUnitId), ct).ConfigureAwait(false))
            throw FleetRules.Conflict("Temporary access must cover the entire trip period.");
    }

    private Task<bool> AllUnitsAsync(CancellationToken ct) =>
        permissions.HasPermissionAsync(Actor.ToString(), OrganizationsPermissions.AccessAll, ct);

    private async Task<Guid[]> UnitIdsAsync(string permission, CancellationToken ct) =>
        (await organizations.ListActiveUnitsAsync(permission, ct).ConfigureAwait(false)).Select(x => x.Id).ToArray();
}
