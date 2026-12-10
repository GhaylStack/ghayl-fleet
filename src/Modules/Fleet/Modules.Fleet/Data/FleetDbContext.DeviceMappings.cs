using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Data;

public sealed partial class FleetDbContext
{
    internal DbSet<FleetDeviceMapping> DeviceMappings => Set<FleetDeviceMapping>();

    private static void ConfigureDeviceMappings(ModelBuilder modelBuilder)
    {
        var map = modelBuilder.Entity<FleetDeviceMapping>();
        Configure(map, "DeviceMappings");
        map.Property(x => x.Closure).HasMaxLength(24);
        map.HasIndex(x => new { x.TenantId, x.InstallationId, x.DeviceId, x.UntilUtc });
        map.HasIndex(x => new { x.TenantId, x.VehicleId, x.UntilUtc });
        map.HasIndex(x => new { x.TenantId, x.ReplacesId }).IsUnique();
        map.HasOne<FleetVehicle>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.VehicleId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        map.HasOne<FleetDeviceMapping>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ReplacesId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}
