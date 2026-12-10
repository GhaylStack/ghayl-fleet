using GhaylFleet.Modules.Fleet.Data;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetStoredDriverSpeedTests
{
    private static readonly DateTimeOffset End = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Start = End.AddHours(-1);
    private static readonly Guid Driver = Guid.NewGuid();
    private static readonly FleetDeviceAuthorization Mapping = new("tenant", Guid.NewGuid(), Guid.NewGuid(),
        Guid.NewGuid(), Guid.NewGuid(), 42, Guid.NewGuid(), 1, FleetDeviceCapability.Diagnostics, Guid.NewGuid(), Guid.NewGuid());
    private static FleetDriverCoverage Proof() => new(Mapping, 2,
        new(Mapping.TenantId, Driver, Mapping.VehicleId, Mapping.InstallationId, Mapping.DeviceId,
            Mapping.Revision, 3, Mapping.MappingId, Guid.NewGuid(), Start, End),
        Start, End, true, [new(Guid.NewGuid(), new string('A', 64)), new(Guid.NewGuid(), new string('B', 64))]);

    private static FleetDriverCoverage? Check(FleetDriverCoverage proof) => proof.Verified(Mapping, Driver, 2, Start, End);

    [Fact]
    public void PostgreSQL_limits_the_exact_mapped_vehicle_history_before_materialization()
    {
        using var db = new FleetDbContextFactory().CreateDbContext([]);
        string sql = FleetService.DriverEvidenceRows(db, Mapping, Start, End).ToQueryString();
        string where = sql[sql.IndexOf("WHERE", StringComparison.Ordinal)..];
        foreach (string predicate in new[] { "TenantId", "VehicleId", "MappingId", "MappingRevision",
            "EventTimeUtc\" >=", "EventTimeUtc\" <", "ORDER BY", "LIMIT" })
            where.ShouldContain(predicate);
    }

    [Fact]
    public void Only_exact_current_authority_and_complete_coverage_are_eligible()
    {
        var proof = Proof();
        Check(proof).ShouldNotBeNull();
        FleetDriverCoverage[] denied =
        [
            proof with { Complete = false }, proof with { DriverRevision = 3 },
            proof with { Mapping = Mapping with { ActorId = Guid.NewGuid() } },
            proof with { Mapping = Mapping with { ApprovalId = Guid.NewGuid() } },
            proof with { Grant = proof.Grant with { VehicleId = Guid.NewGuid() } },
            proof with { Grant = proof.Grant with { DriverId = Guid.NewGuid() } },
            proof with { Grant = proof.Grant with { MappingId = Guid.NewGuid() } },
            proof with { Grant = proof.Grant with { MappingRevision = 2 } },
            proof with { Grant = proof.Grant with { AttributionId = Guid.Empty } },
            proof with { Grant = proof.Grant with { VerifiedFromInclusiveUtc = Start.AddMicroseconds(1) } },
            proof with { UntilExclusiveUtc = End.AddMicroseconds(-1) },
            proof with { Sources = [proof.Sources[0], proof.Sources[0]] },
            proof with { Sources = [proof.Sources[0] with { Id = Guid.Empty }] },
            proof with { Sources = [proof.Sources[0] with { SourceDigest = new string('Z', 64) }] },
            proof with { Sources = Enumerable.Repeat(proof.Sources[0], 1001).ToArray() }
        ];
        foreach (var item in denied) Check(item).ShouldBeNull();
    }

    [Fact]
    public void Recheck_compares_immutable_receipts_and_attribution_independently_of_order()
    {
        var proof = Proof();
        var list = proof.Sources.ToArray();
        var first = Check(proof with { Sources = list }).ShouldNotBeNull();
        Array.Reverse(list);
        first.SameEvidence(Check(proof with { Sources = list })).ShouldBeTrue();
        list[0] = list[0] with { Id = Guid.NewGuid() };
        first.SameEvidence(Check(proof with { Sources = list })).ShouldBeFalse();
        first.SameEvidence(Check(proof with { Sources = [proof.Sources[0] with { SourceDigest = new string('C', 64) }, proof.Sources[1]] })).ShouldBeFalse();
        first.SameEvidence(Check(proof with { Grant = proof.Grant with { AttributionRevision = 4 } })).ShouldBeFalse();
        first.SameEvidence(Check(proof with { Grant = proof.Grant with { AttributionId = Guid.NewGuid() } })).ShouldBeFalse();
        first.SameEvidence(null).ShouldBeFalse();
        proof.ToString().ShouldBe(nameof(FleetDriverCoverage));
        proof.Sources[0].ToString().ShouldBe(nameof(FleetStoredCaptureReference));
    }
}
