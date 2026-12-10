using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace GhaylFleet.Modules.Fleet.Data;

public sealed partial class FleetDbContext
{
    private static void ConfigureMaintenanceRuleTemplates(ModelBuilder modelBuilder)
    {
        var decision = modelBuilder.Entity<FleetMaintenanceRuleTemplateDecision>();
        Configure(decision, "MaintenanceRuleTemplateDecisions");
        decision.Property(x => x.Action).HasMaxLength(16);
        decision.HasOne<FleetMaintenanceRule>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.RuleId }).HasPrincipalKey(x => new { x.TenantId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        decision.HasOne<FleetServiceTemplateVersion>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.TemplateVersionId }).HasPrincipalKey(x => new { x.TenantId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        decision.HasIndex(x => new { x.TenantId, x.RuleId, x.RuleRevision }).IsUnique();
        decision.ToTable("MaintenanceRuleTemplateDecisions", table =>
        {
            table.HasCheckConstraint("CK_MaintenanceRuleTemplateDecisions_Action", """
                "Action" IN ('copied', 'followed', 'advanced', 'detached')
                """);
            table.HasCheckConstraint("CK_MaintenanceRuleTemplateDecisions_Revision", """
                "RuleRevision" > 0 AND "AfterOccurrenceSequence" >= 0
                """);
        });

        foreach (var property in decision.Metadata.GetProperties())
            property.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
    }
}
