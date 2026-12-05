using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Data;

public sealed partial class FleetDbContext
{
    public DbSet<FleetMaintenanceRule> MaintenanceRules => Set<FleetMaintenanceRule>();
    public DbSet<FleetMaintenanceOccurrence> MaintenanceOccurrences => Set<FleetMaintenanceOccurrence>();

    static partial void ConfigureAutomation(ModelBuilder modelBuilder)
    {
        var rule = modelBuilder.Entity<FleetMaintenanceRule>();
        Configure(rule, "MaintenanceRules");
        VehicleReference<FleetMaintenanceRule>(modelBuilder);
        rule.Property(x => x.Name).HasMaxLength(200);
        rule.Property(x => x.Priority).HasMaxLength(16);
        rule.HasIndex(x => new { x.TenantId, x.Enabled, x.NextDueDate });
        rule.HasIndex(x => new { x.TenantId, x.ActiveWorkOrderId }).IsUnique();
        rule.HasOne<FleetWorkOrder>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ActiveWorkOrderId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        rule.ToTable("MaintenanceRules", table =>
        {
            table.HasCheckConstraint("CK_MaintenanceRules_Interval", "\"IntervalDays\" IS NOT NULL OR \"IntervalKm\" IS NOT NULL OR \"IntervalEngineHours\" IS NOT NULL");
            table.HasCheckConstraint("CK_MaintenanceRules_Days", "(\"IntervalDays\" IS NULL AND \"NextDueDate\" IS NULL) OR (\"IntervalDays\" IS NOT NULL AND \"IntervalDays\" BETWEEN 1 AND 36500 AND \"NextDueDate\" IS NOT NULL)");
            table.HasCheckConstraint("CK_MaintenanceRules_Km", "(\"IntervalKm\" IS NULL AND \"NextDueOdometerKm\" IS NULL) OR (\"IntervalKm\" IS NOT NULL AND \"NextDueOdometerKm\" IS NOT NULL AND \"IntervalKm\" > 0 AND \"NextDueOdometerKm\" >= 0)");
            table.HasCheckConstraint("CK_MaintenanceRules_Hours", "(\"IntervalEngineHours\" IS NULL AND \"NextDueEngineHours\" IS NULL) OR (\"IntervalEngineHours\" IS NOT NULL AND \"NextDueEngineHours\" IS NOT NULL AND \"IntervalEngineHours\" > 0 AND \"NextDueEngineHours\" >= 0)");
            table.HasCheckConstraint("CK_MaintenanceRules_GeneratedCount", "\"GeneratedCount\" >= 0");
        });

        var occurrence = modelBuilder.Entity<FleetMaintenanceOccurrence>();
        Configure(occurrence, "MaintenanceOccurrences");
        VehicleReference<FleetMaintenanceOccurrence>(modelBuilder);
        occurrence.Property(x => x.Outcome).HasMaxLength(16);
        occurrence.HasOne<FleetMaintenanceRule>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.RuleId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        occurrence.HasOne<FleetWorkOrder>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.WorkOrderId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        occurrence.HasIndex(x => new { x.TenantId, x.WorkOrderId }).IsUnique();
        occurrence.HasIndex(x => new { x.TenantId, x.RuleId, x.Sequence }).IsUnique();
        occurrence.HasIndex(x => new { x.TenantId, x.RuleId }).IsUnique().HasFilter("\"ClosedOnUtc\" IS NULL");
        occurrence.ToTable("MaintenanceOccurrences", table =>
        {
            table.HasCheckConstraint("CK_MaintenanceOccurrences_Sequence", "\"Sequence\" > 0");
            table.HasCheckConstraint("CK_MaintenanceOccurrences_Outcome", "(\"ClosedOnUtc\" IS NULL AND \"Outcome\" IS NULL) OR (\"ClosedOnUtc\" IS NOT NULL AND \"Outcome\" IS NOT NULL AND \"Outcome\" IN ('completed', 'cancelled'))");
        });
    }
}
