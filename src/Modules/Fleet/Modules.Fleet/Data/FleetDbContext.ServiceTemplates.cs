using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace GhaylFleet.Modules.Fleet.Data;

public sealed partial class FleetDbContext
{
    internal static void ConfigureServiceTemplates(ModelBuilder modelBuilder)
    {
        var template = modelBuilder.Entity<FleetServiceTemplate>();
        Configure(template, "ServiceTemplates");
        template.Property(x => x.UnitId).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        template.ToTable("ServiceTemplates", table =>
            table.HasCheckConstraint("CK_ServiceTemplates_Revision", """
                "Revision" > 0
                """));

        var version = modelBuilder.Entity<FleetServiceTemplateVersion>();
        Configure(version, "ServiceTemplateVersions");
        version.Property(x => x.Name).HasMaxLength(200);
        version.Property(x => x.Priority).HasMaxLength(16);
        version.HasIndex(x => new { x.TenantId, x.TemplateId, x.Version }).IsUnique();
        version.HasOne<FleetServiceTemplate>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.TemplateId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        version.ToTable("ServiceTemplateVersions", table =>
        {
            table.HasCheckConstraint("CK_ServiceTemplateVersions_Version", """
                "Version" > 0
                """);
            table.HasCheckConstraint("CK_ServiceTemplateVersions_Interval", """
                "IntervalDays" IS NOT NULL OR "IntervalKm" IS NOT NULL OR "IntervalEngineHours" IS NOT NULL
                """);
            table.HasCheckConstraint("CK_ServiceTemplateVersions_Days", """
                "IntervalDays" IS NULL OR "IntervalDays" BETWEEN 1 AND 36500
                """);
            table.HasCheckConstraint("CK_ServiceTemplateVersions_Km", """
                "IntervalKm" IS NULL OR ("IntervalKm" > 0 AND "IntervalKm" <= 100000000)
                """);
            table.HasCheckConstraint("CK_ServiceTemplateVersions_Hours", """
                "IntervalEngineHours" IS NULL OR ("IntervalEngineHours" > 0 AND "IntervalEngineHours" <= 10000000)
                """);
            table.HasCheckConstraint("CK_ServiceTemplateVersions_Priority", """
                "Priority" IN ('low', 'normal', 'high', 'critical')
                """);
        });

        foreach (var property in version.Metadata.GetProperties())
            property.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
    }
}
