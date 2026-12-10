using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Auditing.Contracts;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Data;
using GhaylFleet.Modules.Fleet.Domain;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetDiagnosticStorageTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 9, 0, 0, TimeSpan.Zero);

    private static ApprovedDiagnosticSource Policy()
    {
        var binding = new FleetDeviceAuthorization("tenant", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), 42, Guid.NewGuid(), 1, FleetDeviceCapability.Diagnostics, Guid.NewGuid(), Guid.NewGuid());
        var support = new FleetPidSupport(true, true, true);
        return new(binding, support, true, support, TimeSpan.FromDays(2), new UnusedSource());
    }

    private static FleetDiagnosticCapture Sample(ApprovedDiagnosticSource policy) =>
        new FleetDiagnosticCapture(policy.Mapping.TenantId, policy.Mapping.InstallationId, policy.Mapping.VehicleId,
            policy.Mapping.DeviceId, policy.Mapping.Revision, "Private-Capture", Now.AddMinutes(-2), Now.AddMinutes(-1),
            [new("0D", 30, "mph")], [new("P0123", "pending")],
            [new(1, "P0123", Now.AddMinutes(-4), [new("05", 212, "degF")])]) { MappingId = policy.Mapping.MappingId };

    private static FleetStoredDiagnostic Prepare(ApprovedDiagnosticSource policy, FleetDiagnosticCapture sample) =>
        FleetDiagnosticStorage.Prepare(policy, sample, Now.AddMinutes(-5), Now, Now);

    [Fact]
    public void Preserve_typed_provenance_and_first_observation_and_expire_the_entire_capture_with_its_oldest_frame()
    {
        var policy = Policy();
        var row = Prepare(policy, Sample(policy));
        row.TenantId = policy.Mapping.TenantId;
        row.ExpiresUtc.ShouldBe(Now.AddMinutes(-4).AddDays(2));
        row.RecordedById.ShouldBe(policy.Mapping.ActorId);
        row.ToString().ShouldNotContain("Private-Capture");
        var restored = FleetDiagnosticStorage.Restore(row, policy, Now.AddMinutes(5));
        restored.MappingId.ShouldBe(policy.Mapping.MappingId);
        restored.ObservedOnUtc.ShouldBe(Now);
        restored.ProviderReceivedUtc.ShouldBe(Now.AddMinutes(-1));
        restored.EventTimeUtc.ShouldBe(Now.AddMinutes(-2));
        restored.Readings.Single(x => x.Pid == "0D").Value.ShouldBe(48.280320m);
        restored.TroubleCodes.Single().ReportedState.ShouldBe("pending");
        restored.FreezeFrames.Single().Readings.Single(x => x.Pid == "05").Value.ShouldBe(100);
        Should.Throw<CustomException>(() => FleetDiagnosticStorage.Restore(row, policy, row.ExpiresUtc));
        Should.Throw<CustomException>(() => FleetDiagnosticStorage.Restore(row, policy with { TroubleCodes = false }, Now));
        Should.Throw<CustomException>(() => FleetDiagnosticStorage.Restore(row,
            policy with { Mapping = policy.Mapping with { MappingId = Guid.NewGuid() } }, Now));
    }

    [Fact]
    public void Digest_covers_exact_source_even_when_normalization_omits_unsupported_values()
    {
        var policy = Policy();
        var sample = Sample(policy) with { Readings = [new("FF", 123, "unknown")] };
        var first = Prepare(policy, sample);
        var replay = FleetDiagnosticStorage.Prepare(policy, sample, Now.AddMinutes(-5), Now, Now.AddMinutes(2));
        replay.SourceDigest.ShouldBe(first.SourceDigest);
        var changed = Prepare(policy, sample with { Readings = [new("FF", 124, "unknown")] });
        changed.SourceDigest.ShouldNotBe(first.SourceDigest);
        changed.SnapshotJson.ShouldBe(first.SnapshotJson);
        first.SnapshotJson.ShouldNotContain("unknown");
    }

    [Fact]
    public void Reject_wrong_identity_unbounded_sections_precision_loss_and_expired_evidence()
    {
        var policy = Policy();
        var sample = Sample(policy);
        foreach (var invalid in new[]
        {
            sample with { MappingId = null }, sample with { MappingId = Guid.NewGuid() },
            sample with { DeviceId = 99 }, sample with { TenantId = "other" },
            sample with { EventTime = sample.EventTime.AddTicks(1) },
            sample with { Readings = [new("0D", 20, new string('x', 10000))] },
            sample with { Readings = Enumerable.Repeat<FleetPidSample?>(null, 33).ToArray() },
            sample with { TroubleCodes = Enumerable.Repeat<FleetTroubleCode?>(null, 65).ToArray() },
            sample with { FreezeFrames = Enumerable.Repeat<FleetFreezeCapture?>(null, 17).ToArray() }
        })
            Should.Throw<CustomException>(() => Prepare(policy, invalid)).ToString().ShouldNotContain("Private-Capture");
        Should.Throw<CustomException>(() => Prepare(policy with { Retention = TimeSpan.FromMinutes(3) }, sample));
        Should.Throw<CustomException>(() => Prepare(policy with { Retention = TimeSpan.FromDays(366) }, sample));
        FleetDiagnosticStorage.Approved(policy.Mapping, null).ShouldBeFalse();
        FleetDiagnosticStorage.Approved(policy.Mapping with { Capability = FleetDeviceCapability.Position }, policy).ShouldBeFalse();
    }

    [Fact]
    public void Aggregate_limit_applies_even_when_each_section_fits_its_individual_cap()
    {
        var policy = Policy();
        var samples = Enumerable.Range(32, 32).Select(i => new FleetPidSample(
            i.ToString("X2", System.Globalization.CultureInfo.InvariantCulture), decimal.MaxValue, new string('<', 16))).ToArray();
        var frames = Enumerable.Range(0, 16).Select(i =>
            new FleetFreezeCapture(i, "P0123", Now.AddMinutes(-4), samples)).ToArray();
        var sample = Sample(policy) with { Readings = samples, FreezeFrames = frames };
        System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(sample).Length.ShouldBeGreaterThan(65536);
        Should.Throw<CustomException>(() => Prepare(policy, sample));
    }

    [Fact]
    public void Tenant_keys_and_update_guards_protect_private_evidence()
    {
        using var db = new FleetDbContextFactory().CreateDbContext([]);
        var entity = db.Model.FindEntityType(typeof(FleetStoredDiagnostic)).ShouldNotBeNull();
        typeof(IAuditExempt).IsAssignableFrom(entity.ClrType).ShouldBeTrue();
        entity.GetProperties().All(x => x.GetAfterSaveBehavior() == PropertySaveBehavior.Throw).ShouldBeTrue();
        entity.GetForeignKeys().Count().ShouldBe(2);
        entity.GetForeignKeys().All(x => x.DeleteBehavior == DeleteBehavior.Restrict &&
            x.Properties.Any(p => p.Name == "TenantId")).ShouldBeTrue();
        entity.GetIndexes().ShouldContain(x => x.IsUnique && x.Properties.Select(p => p.Name)
            .SequenceEqual(new[] { "TenantId", "MappingId", "MappingRevision", "CaptureId" }));
    }

    private sealed class UnusedSource : IFleetDiagnosticSource
    {
        public Task<FleetDiagnosticCapture?> ReadAsync(FleetDiagnosticGrant grant, DateTimeOffset fromUtc,
            DateTimeOffset toUtc, CancellationToken ct) => throw new NotSupportedException();
    }
}
