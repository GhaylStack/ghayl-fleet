using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Data;

public sealed partial class FleetDbContext
{
    internal DbSet<FleetFuelCardDecision> FuelCardDecisions => Set<FleetFuelCardDecision>();
    internal DbSet<FleetFuelCardReviewHead> FuelCardReviewHeads => Set<FleetFuelCardReviewHead>();

    private static void ConfigureFuelCardReviews(ModelBuilder modelBuilder)
    {
        var decision = modelBuilder.Entity<FleetFuelCardDecision>();
        Configure(decision, "FuelCardDecisions");
        decision.Property(x => x.Action).HasMaxLength(12);
        decision.Property(x => x.Reason).HasMaxLength(16);
        decision.Property(x => x.State).HasMaxLength(12);
        decision.HasIndex(x => new { x.TenantId, x.EvidenceId, x.Sequence }).IsUnique();
        decision.HasIndex(x => new { x.TenantId, x.RequestId }).IsUnique();
        decision.HasOne<FleetFuelCardTransaction>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.EvidenceId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        decision.HasOne<FleetFuelEntry>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.FuelEntryId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        decision.HasOne<FleetFuelCardDecision>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.EvidenceId, x.PreviousDecisionId })
            .HasPrincipalKey(x => new { x.TenantId, x.EvidenceId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        decision.ToTable("FuelCardDecisions", table =>
        {
            table.HasCheckConstraint("CK_FuelCardDecisions_Sequence", """
                "Revision" = 1 AND "EvidenceRevision" > 0 AND "VehicleRevision" > 0 AND
                (("Sequence" = 1 AND "PreviousDecisionId" IS NULL) OR
                 ("Sequence" > 1 AND "PreviousDecisionId" IS NOT NULL AND "PreviousDecisionId" <> "Id"))
                """);
            table.HasCheckConstraint("CK_FuelCardDecisions_Link", """
                (("State" = 'matched' AND "FuelEntryId" IS NOT NULL AND "FuelRevision" IS NOT NULL AND "FuelRevision" > 0)
                OR ("State" IN ('unmatched', 'rejected') AND "FuelEntryId" IS NULL AND "FuelRevision" IS NULL))
                """);
            table.HasCheckConstraint("CK_FuelCardDecisions_Codes", """
                ("Action" = 'match' AND "Reason" = 'verified' AND "State" = 'matched') OR
                ("Action" = 'reject' AND "Reason" IN ('duplicate', 'unrelated', 'disputed') AND "State" = 'rejected') OR
                ("Action" = 'unmatch' AND "Reason" IN ('wrong-link', 'disputed') AND "State" = 'unmatched') OR
                ("Action" = 'correct' AND "Reason" = 'wrong-link' AND "State" = 'matched') OR
                ("Action" = 'correct' AND "Reason" = 'reopen' AND "State" = 'unmatched')
                """);
        });

        var head = modelBuilder.Entity<FleetFuelCardReviewHead>();
        Configure(head, "FuelCardReviewHeads");
        head.HasIndex(x => new { x.TenantId, x.EvidenceId }).IsUnique();
        head.HasIndex(x => new { x.TenantId, x.FuelEntryId }).IsUnique().HasFilter("\"FuelEntryId\" IS NOT NULL");
        head.HasOne<FleetFuelCardDecision>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.EvidenceId, x.DecisionId })
            .HasPrincipalKey(x => new { x.TenantId, x.EvidenceId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        head.HasOne<FleetFuelEntry>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.FuelEntryId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        GuardFuelCardHistory();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        GuardFuelCardHistory();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void GuardFuelCardHistory()
    {
        foreach (var entry in ChangeTracker.Entries())
        {
            if ((entry.Entity is FleetFuelCardDecision or FleetFuelCardTransaction &&
                    entry.State is EntityState.Modified or EntityState.Deleted) ||
                (entry.Entity is FleetFuelCardReviewHead && entry.State == EntityState.Deleted))
                throw new InvalidOperationException("Fuel-card evidence and review history must be preserved.");
        }
    }
}
