using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed partial class FleetService
{
    private const string ChargingImportSource = "csv";

    public Task<FleetChargingImportResult> ImportChargingEventsAsync(ImportFleetChargingRequest request,
        bool validateOnly, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return validateOnly ? writer.ReadLockedAsync(PlanAndApplyAsync, ct) : writer.WriteAsync(PlanAndApplyAsync, ct);

        async Task<FleetChargingImportResult> PlanAndApplyAsync()
        {
            await access.RequireCurrentPermissionAsync(FleetPermissions.Manage, ct).ConfigureAwait(false);
            if (request.Rows is not { Count: >= 1 and <= 100 } ||
                request.Rows.Any(row => row is null || row.VehicleId == Guid.Empty || row.TransactionId == Guid.Empty))
                throw FleetRules.Invalid("Enter between 1 and 100 complete charging rows with vehicle and transaction identifiers.");

            var rows = request.Rows.Select(row => row!).ToArray();
            var transactionIds = rows.Select(row => row.TransactionId).Distinct().ToArray();
            if (transactionIds.Length != rows.Length)
                throw FleetRules.Invalid("Each charging transaction must appear only once in the import.");

            var vehicleIds = rows.Select(row => row.VehicleId).Distinct().ToArray();
            var vehicles = await db.Vehicles.AsNoTracking().Where(vehicle => vehicleIds.Contains(vehicle.Id))
                .ToDictionaryAsync(vehicle => vehicle.Id, ct).ConfigureAwait(false);
            if (vehicles.Count != vehicleIds.Length) throw FleetRules.Missing();
            await access.RequireCurrentSensitiveOwnersAsync(vehicles.Values.Select(vehicle => vehicle.UnitId),
                FleetPermissions.Manage, ct).ConfigureAwait(false);

            var existing = await db.ChargingEvents.AsNoTracking().Where(entry => transactionIds.Contains(entry.TransactionId))
                .Select(entry => new { entry.Id, entry.TransactionId, entry.VehicleId, entry.Source })
                .ToDictionaryAsync(entry => entry.TransactionId, ct).ConfigureAwait(false);
            var importedIds = existing.Values.Where(entry => entry.Source == ChargingImportSource && vehicles.ContainsKey(entry.VehicleId))
                .Select(entry => entry.Id).ToArray();
            var originals = await db.ChargingRevisions.AsNoTracking()
                .Where(revision => importedIds.Contains(revision.EventId) && revision.EventRevision == 1)
                .ToDictionaryAsync(revision => revision.EventId, ct).ConfigureAwait(false);

            var now = Now;
            string currency = await ChargingCurrencyAsync(ct).ConfigureAwait(false);
            var inserts = new List<(CreateFleetChargingRequest Row, ChargingValues Values)>();
            foreach (var row in rows)
            {
                var values = ValidateChargingValues(row.StartedOnUtc, row.EndedOnUtc, row.EnergyKwh,
                    row.TotalCost, row.Currency, row.Location, currency, now);
                if (existing.TryGetValue(row.TransactionId, out var entry))
                {
                    if (entry.VehicleId != row.VehicleId || !originals.TryGetValue(entry.Id, out var original) ||
                        values != new ChargingValues(original.StartedOnUtc, original.EndedOnUtc, original.StartOffsetMinutes,
                            original.EndOffsetMinutes, original.EnergyKwh, original.TotalCost, original.Currency, original.Location))
                        throw FleetRules.Conflict("This charging transaction identifier is already in use.");
                    continue;
                }

                var vehicle = vehicles[row.VehicleId];
                if (vehicle.FuelType is not ("electric" or "hybrid") || vehicle.TechnicalStatus == "retired")
                    throw FleetRules.Invalid("Charging import requires active electric or hybrid vehicles.");
                inserts.Add((row, values));
            }

            // Construct tracked entities only after checking every row. The
            // confirmation reruns this plan under the same tenant writer lock.
            if (!validateOnly)
            {
                foreach (var (row, values) in inserts)
                {
                    var entry = writer.New(new FleetChargingEvent
                    {
                        VehicleId = row.VehicleId, UnitId = vehicles[row.VehicleId].UnitId,
                        TransactionId = row.TransactionId, Source = ChargingImportSource
                    });
                    db.ChargingEvents.Add(entry);
                    SaveChargingRevision(entry, values, reason: null);
                }
            }

            return new(rows.Length, inserts.Count, rows.Length - inserts.Count);
        }
    }
}
