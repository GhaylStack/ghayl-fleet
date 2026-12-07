using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using GhaylFleet.Modules.Fleet.Localization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed partial class FleetService
{
    // The transport must supply an explicit mode and enforce its own stream
    // limit before buffering. The existing service rechecks permission and
    // canonical validation under the tenant transaction lock.
    internal async Task<int> ImportFuelCardJsonAsync(ReadOnlyMemory<byte> body, bool validateOnly, CancellationToken ct)
    {
        await access.RequireAsync(FleetPermissions.Manage, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        var rows = FleetFuelCardJson.Read(body);
        return await ImportFuelCardEvidenceAsync(rows, validateOnly, ct).ConfigureAwait(false);
    }

    // Future routes must suppress HTTP audit body capture before authorization.
    // This adapter remains unexposed while the upstream audit and logging contract
    // and actual runtime tests are pending.
    internal async Task<int> ImportFuelCardRequestAsync(HttpRequest request, bool validateOnly, CancellationToken ct)
    {
        await access.RequireAsync(FleetPermissions.Manage, ct).ConfigureAwait(false);
        var rows = await FleetFuelCardRequest.ReadAsync(request, ct).ConfigureAwait(false);
        return await ImportFuelCardEvidenceAsync(rows, validateOnly, ct).ConfigureAwait(false);
    }

    // Internal only. An HTTP contract, body limits, safe logging and a localized
    // confirmation workflow must be reviewed before exposing this operation.
    internal Task<int> ImportFuelCardEvidenceAsync(IReadOnlyList<FuelCardImportRow?>? rows,
        bool validateOnly, CancellationToken ct) => writer.WriteAsync(async () =>
    {
        // The writer serializes changes with the tenant's ownership, permissions,
        // settings and other imports. Revalidate even after a successful preview.
        await access.RequireAsync(FleetPermissions.Manage, ct).ConfigureAwait(false);
        var settings = await SettingsAsync(ct).ConfigureAwait(false);
        var validated = FleetFuelCardValidation.Validate(rows, settings.Currency, Now);

        // Vehicle codes in Fleet are stored in invariant uppercase. Never use
        // temporary beneficiary access for importing financial evidence.
        var codes = validated.Select(x => x.VehicleCode.ToUpperInvariant())
            .Distinct(StringComparer.Ordinal).ToArray();
        var owned = await access.ScopeAsync(db.Vehicles, FleetPermissions.Manage, ct).ConfigureAwait(false);
        var vehicles = await owned.Where(x => codes.Contains(x.Code)).AsNoTracking()
            .ToDictionaryAsync(x => x.Code, StringComparer.Ordinal, ct).ConfigureAwait(false);

        // Resolve the entire batch before checking existing references or adding
        // anything to the change tracker. Do not reveal inaccessible vehicle data.
        for (int index = 0; index < validated.Count; index++)
        {
            var row = validated[index];
            if (!vehicles.TryGetValue(row.VehicleCode.ToUpperInvariant(), out var vehicle))
                throw FleetRules.Missing();
            if (vehicle.FuelType == "electric" || vehicle.TechnicalStatus == "retired")
                throw FleetRules.Invalid("Vehicle is not eligible for fuel-card evidence.")
                    .Localized<FleetResources>("Fleet.FuelCardVehicleIneligible", index + 1);
        }

        // Check active unit and scope even for callers with AccessAll, matching
        // the existing UnitAsync contract. Null means a shared workspace record.
        foreach (Guid? unit in vehicles.Values.Select(x => x.UnitId).Distinct())
            await access.UnitAsync(unit, FleetPermissions.Manage, ct).ConfigureAwait(false);

        // Reference uniqueness spans the workspace, not an organizational unit.
        // Return only a generic conflict, never the existing row, owner or reference.
        foreach (var group in validated.GroupBy(x => x.Provider, StringComparer.Ordinal))
        {
            string provider = group.Key;
            string[] references = group.Select(x => x.TransactionId).ToArray();
            if (await db.FuelCardTransactions.AnyAsync(x =>
                x.Provider == provider && references.Contains(x.TransactionId), ct).ConfigureAwait(false))
                throw FleetRules.Conflict("Fuel-card batch conflicts with existing evidence.")
                    .Localized<FleetResources>("Fleet.FuelCardExistingConflict");
        }

        if (validateOnly) return validated.Count;
        foreach (var row in validated)
        {
            var vehicle = vehicles[row.VehicleCode.ToUpperInvariant()];
            var evidence = writer.New(new FleetFuelCardTransaction
            {
                VehicleId = vehicle.Id, UnitId = vehicle.UnitId,
                Provider = row.Provider, TransactionId = row.TransactionId,
                OccurredOnUtc = row.OccurredOnUtc, Amount = row.Amount,
                Currency = row.Currency, Litres = row.Litres, OdometerKm = row.OdometerKm
            });
            db.FuelCardTransactions.Add(evidence);
            // Audit contains the entity ID and actor, not source identifiers,
            // amounts, vehicle codes or the contents of the supplied file.
            writer.Record(evidence, "fuel-card-transaction", "imported", string.Empty);
        }
        return validated.Count;
    }, ct);
}
