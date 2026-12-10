using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed partial class FleetService
{
    private const string OfflineInspectionGrantPurpose = "GhaylFleet.InspectionCaptureGrant.v1";

    public async Task<FleetOfflineInspectionGrant> GrantOfflineInspectionAsync(Guid vehicleId,
        IDataProtectionProvider protection, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(protection);
        var vehicle = await OwnedInspectionVehicleAsync(vehicleId, ct).ConfigureAwait(false);
        if (vehicle.TechnicalStatus == "retired") throw FleetRules.Conflict("A retired vehicle cannot be inspected for active operation.");
        var grant = new InspectionCaptureGrant(access.Tenant, access.Actor, vehicle.Id, vehicle.Revision);
        var token = protection.CreateProtector(OfflineInspectionGrantPurpose).Protect(JsonSerializer.Serialize(grant));
        return new(vehicle.Id, vehicle.Revision, token);
    }

    public Task<FleetInspectionDto> SubmitOfflineInspectionAsync(SubmitFleetInspectionRequest request,
        IDataProtectionProvider protection, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(protection);
        if (request.OperationId == Guid.Empty || request.ExpectedVehicleRevision <= 0 || request.Inspection is null ||
            request.CaptureGrant is not { Length: > 0 and <= 2048 })
            throw FleetRules.Invalid("Invalid offline inspection submission.");

        return writer.WriteAsync(async () =>
        {
            var vehicle = await OwnedInspectionVehicleAsync(request.Inspection.VehicleId, ct).ConfigureAwait(false);
            var requiredGrant = new InspectionCaptureGrant(access.Tenant, access.Actor, vehicle.Id, request.ExpectedVehicleRevision);
            if (ReadInspectionGrant(protection, request.CaptureGrant) != requiredGrant)
                throw FleetRules.Conflict("Offline inspection capture authorization is no longer valid.");

            // A reported offline failure enters the normal repair-verification workflow.
            // Offline input cannot clear a lock or choose a lower safety classification.
            var impact = PrepareInspection(request.Inspection with { BlocksOperation = true, CreateWorkOrder = true });
            var digest = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
            {
                VehicleId = vehicle.Id, request.ExpectedVehicleRevision,
                Odometer = impact.OdometerKm.ToString("G29", CultureInfo.InvariantCulture),
                impact.Items, impact.Notes, impact.Blocks, impact.CreateWorkOrder
            })));
            var receipt = await db.InspectionSyncReceipts.AsNoTracking()
                .SingleOrDefaultAsync(x => x.OperationId == request.OperationId, ct).ConfigureAwait(false);
            if (receipt is not null)
            {
                if (receipt.CreatedBy != access.Actor.ToString() || receipt.Digest != digest || receipt.UnitId != vehicle.UnitId)
                    throw FleetRules.Conflict("Offline inspection operation conflicts with an existing submission.");
                var existing = await db.Inspections.AsNoTracking()
                    .SingleAsync(x => x.Id == receipt.InspectionId && x.VehicleId == vehicle.Id, ct).ConfigureAwait(false);
                return FleetProjection.Inspection(existing);
            }

            FleetRules.Revision(vehicle.Revision, request.ExpectedVehicleRevision);
            var inspection = await RecordInspectionAsync(vehicle, impact, ct).ConfigureAwait(false);
            db.InspectionSyncReceipts.Add(writer.New(new FleetInspectionSyncReceipt
            {
                OperationId = request.OperationId, InspectionId = inspection.Id, UnitId = vehicle.UnitId, Digest = digest
            }));
            return FleetProjection.Inspection(inspection);
        }, ct);
    }

    private async Task<FleetVehicle> OwnedInspectionVehicleAsync(Guid vehicleId, CancellationToken ct)
    {
        var owned = await access.ScopeAsync(db.Vehicles, FleetPermissions.Maintain, ct).ConfigureAwait(false);
        var vehicle = await owned.SingleOrDefaultAsync(x => x.Id == vehicleId, ct).ConfigureAwait(false)
            ?? throw FleetRules.Missing();
        await access.UnitAsync(vehicle.UnitId, FleetPermissions.Maintain, ct).ConfigureAwait(false);
        return vehicle;
    }

    private static InspectionCaptureGrant? ReadInspectionGrant(IDataProtectionProvider protection, string token)
    {
        try
        {
            return JsonSerializer.Deserialize<InspectionCaptureGrant>(
                protection.CreateProtector(OfflineInspectionGrantPurpose).Unprotect(token));
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or FormatException)
        {
            return null;
        }
    }

    private sealed record InspectionCaptureGrant(string Tenant, Guid Actor, Guid Vehicle, int Revision);
}
