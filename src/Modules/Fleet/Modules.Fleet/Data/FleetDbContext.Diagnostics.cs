using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace GhaylFleet.Modules.Fleet.Data;

public sealed partial class FleetDbContext
{
    internal DbSet<FleetStoredDiagnostic> StoredDiagnostics => Set<FleetStoredDiagnostic>();

    private static void ConfigureStoredDiagnostics(ModelBuilder modelBuilder)
    {
        var row = modelBuilder.Entity<FleetStoredDiagnostic>();
        Configure(row, "DiagnosticCaptures");
        row.Property(x => x.CaptureId).HasMaxLength(100).UseCollation("C");
        row.Property(x => x.ProfileDigest).HasMaxLength(64);
        row.Property(x => x.SourceDigest).HasMaxLength(64);
        row.HasOne<FleetDeviceMapping>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.MappingId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        VehicleReference<FleetStoredDiagnostic>(modelBuilder);
        row.HasIndex(x => new { x.TenantId, x.MappingId, x.MappingRevision, x.CaptureId }).IsUnique();
        row.HasIndex(x => new { x.TenantId, x.MappingId, x.EventTimeUtc });
        row.HasIndex(x => new { x.TenantId, x.ExpiresUtc });
        row.ToTable("DiagnosticCaptures", table =>
        {
            table.HasCheckConstraint("CK_DiagnosticCaptures_Identity", """
                "Revision" = 1 AND "MappingRevision" > 0 AND "DeviceId" > 0
                AND "CaptureId" ~ '^[A-Za-z0-9_.-]{1,100}$' AND "ProfileDigest" ~ '^[A-F0-9]{64}$'
                AND "SourceDigest" ~ '^[A-F0-9]{64}$'
                """);
            table.HasCheckConstraint("CK_DiagnosticCaptures_Time", """
                "EarliestEventUtc" <= "EventTimeUtc" AND "EventTimeUtc" <= "ProviderReceivedUtc"
                AND "ProviderReceivedUtc" <= "FirstObservedUtc" AND "FirstObservedUtc" < "ExpiresUtc"
                AND "ExpiresUtc" <= "EarliestEventUtc" + interval '8760 hours'
                """);
            table.HasCheckConstraint("CK_DiagnosticCaptures_Size", """octet_length("SnapshotJson") BETWEEN 1 AND 131072""");
        });

        foreach (var property in row.Metadata.GetProperties())
            property.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
    }
}
