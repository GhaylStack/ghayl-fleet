using System.Net;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

[Collection("fleet-postgres")]
public sealed class FleetServiceTemplateTests(FleetDatabaseFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static string Tenant() => "templates-" + Guid.NewGuid().ToString("N");

    [Fact]
    public async Task Validates_recurrence_before_writing()
    {
        await using var session = database.Open(Tenant());
        var request = new CreateFleetServiceTemplateRequest(null, new("Periodic service"));
        var missing = await Should.ThrowAsync<CustomException>(() => session.Service.CreateServiceTemplateAsync(request, Ct));
        missing.MessageKey.ShouldBe("Fleet.AutomationIntervalRequired");
        var days = await Should.ThrowAsync<CustomException>(() => session.Service.CreateServiceTemplateAsync(
            request with { Definition = request.Definition with { IntervalDays = 36501 } }, Ct));
        days.MessageKey.ShouldBe("Fleet.AutomationDaysRange");
        var invalidDistance = await Should.ThrowAsync<CustomException>(() => session.Service.CreateServiceTemplateAsync(
            request with { Definition = request.Definition with { IntervalKm = -1 } }, Ct));
        invalidDistance.MessageKey.ShouldBe("Fleet.NumberPositive");
        var precision = await Should.ThrowAsync<CustomException>(() => session.Service.CreateServiceTemplateAsync(
            request with { Definition = request.Definition with { IntervalEngineHours = 1.0001m } }, Ct));
        precision.MessageKey.ShouldBe("Fleet.NumberPrecision");
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Publishing_appends_a_revision_and_preserves_definition_and_attribution()
    {
        string tenant = Tenant();
        var unit = Guid.NewGuid();
        var created = await database.RunAsync(tenant, service => service.CreateServiceTemplateAsync(
            new(unit, new("  فحص دوري  ", IntervalDays: 30, Priority: "High")), Ct), units: [unit]);
        created.Revision.ShouldBe(1);
        created.CurrentVersion.Definition.Name.ShouldBe("فحص دوري");
        created.CurrentVersion.Definition.Priority.ShouldBe("high");
        var revised = await database.RunAsync(tenant, service => service.PublishServiceTemplateVersionAsync(created.Id,
            new(created.Revision, new("Engine check", IntervalEngineHours: 200, BlocksOperation: true)), Ct), units: [unit]);
        revised.Revision.ShouldBe(2);
        revised.CurrentVersion.Version.ShouldBe(2);
        revised.CurrentVersion.Definition.IntervalDays.ShouldBeNull();
        revised.CurrentVersion.Definition.IntervalEngineHours.ShouldBe(200);
        revised.UnitId.ShouldBe(unit);

        await using var read = database.Open(tenant, units: [unit]);
        var first = await read.Service.GetServiceTemplateVersionAsync(created.Id, 1, Ct);
        first.ShouldBe(created.CurrentVersion);
        (await read.Service.GetServiceTemplateAsync(created.Id, Ct)).ShouldBe(revised);
        var newest = await read.Service.ListServiceTemplateVersionsAsync(created.Id, new(PageSize: 1), Ct);
        newest.TotalCount.ShouldBe(2);
        newest.Items.Single().Version.ShouldBe(2);
        var older = await read.Service.ListServiceTemplateVersionsAsync(created.Id, new(Page: 2, PageSize: 1), Ct);
        older.Items.Single().Version.ShouldBe(1);

        var versions = await read.Db.Set<FleetServiceTemplateVersion>().Where(x => x.TemplateId == created.Id)
            .OrderBy(x => x.Version).ToArrayAsync(Ct);
        Guid.TryParse(versions[0].CreatedBy, out Guid firstActor).ShouldBeTrue();
        Guid.TryParse(versions[1].CreatedBy, out Guid secondActor).ShouldBeTrue();
        secondActor.ShouldNotBe(firstActor);
        (await read.Db.Activity.CountAsync(x => x.EntityId == created.Id && x.EntityType == "service-template", Ct))
            .ShouldBe(2);
        read.Db.Entry(versions[0]).Property(x => x.Name).CurrentValue = "Rewritten";
        await Should.ThrowAsync<InvalidOperationException>(() => read.Db.SaveChangesAsync(Ct));
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Current_library_search_and_mutations_obey_tenant_and_owner_scope()
    {
        string tenant = Tenant();
        var owner = Guid.NewGuid();
        var other = Guid.NewGuid();
        var definition = new FleetServiceTemplateDefinition("Monthly 100% service", IntervalDays: 30);
        var orgTemplate = await database.RunAsync(tenant, service => service.CreateServiceTemplateAsync(new(owner, definition), Ct));
        var sharedTemplate = await database.RunAsync(tenant, service => service.CreateServiceTemplateAsync(
            new(null, definition with { Name = "Shared monthly service" }), Ct));

        var visible = await database.RunAsync(tenant,
            service => service.ListServiceTemplatesAsync(new(Search: "Monthly", PageSize: 1), Ct), units: [other]);
        visible.TotalCount.ShouldBe(1);
        visible.Items.Single().Id.ShouldBe(sharedTemplate.Id);
        var literalPercent = await database.RunAsync(tenant,
            service => service.ListServiceTemplatesAsync(new(Search: "100% service"), Ct), units: [owner]);
        literalPercent.Items.Single().Id.ShouldBe(orgTemplate.Id);

        await using var unrelated = database.Open(tenant, units: [other]);
        var missing = await Should.ThrowAsync<CustomException>(() => unrelated.Service.GetServiceTemplateVersionAsync(orgTemplate.Id, 1, Ct));
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await Should.ThrowAsync<CustomException>(() => unrelated.Service.PublishServiceTemplateVersionAsync(orgTemplate.Id, new(1, definition), Ct));
        await Should.ThrowAsync<CustomException>(() => unrelated.Service.CreateServiceTemplateAsync(new(owner, definition), Ct));
        await Should.ThrowAsync<ForbiddenException>(() => unrelated.Service.PublishServiceTemplateVersionAsync(sharedTemplate.Id, new(1, definition), Ct));
        await Should.ThrowAsync<ForbiddenException>(() => unrelated.Service.CreateServiceTemplateAsync(new(null, definition), Ct));

        await using var viewOnly = database.Open(tenant, units: [owner], permissions: [FleetPermissions.View]);
        await Should.ThrowAsync<ForbiddenException>(() => viewOnly.Service.PublishServiceTemplateVersionAsync(orgTemplate.Id, new(1, definition), Ct));
        var outsider = await Should.ThrowAsync<CustomException>(() => database.RunAsync(Tenant(),
            service => service.GetServiceTemplateAsync(orgTemplate.Id, Ct)));
        outsider.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Concurrent_publications_with_the_same_expected_revision_append_only_once()
    {
        string tenant = Tenant();
        var initial = await database.RunAsync(tenant, service => service.CreateServiceTemplateAsync(
            new(null, new("Initial", IntervalDays: 30)), Ct));
        var changes = await Task.WhenAll(PublishOnceAsync("First"), PublishOnceAsync("Second"));
        changes.Count(applied => applied).ShouldBe(1);
        var history = await database.RunAsync(tenant, service => service.ListServiceTemplateVersionsAsync(initial.Id, new(), Ct));
        history.Items.Select(x => x.Version).ShouldBe([2, 1]);
        history.Items[1].Definition.Name.ShouldBe("Initial");

        async Task<bool> PublishOnceAsync(string name)
        {
            try
            {
                await database.RunAsync(tenant, service => service.PublishServiceTemplateVersionAsync(initial.Id,
                    new(initial.Revision, new(name, IntervalDays: 45)), Ct));
                return true;
            }
            catch (CustomException exception) when (exception.MessageKey == "Fleet.StaleRevision")
            {
                exception.StatusCode.ShouldBe(HttpStatusCode.Conflict);
                return false;
            }
        }
    }

    [Fact(Skip = "Requires FLEET_TEST_CONNECTION", SkipUnless = nameof(FleetDatabaseFixture.Available), SkipType = typeof(FleetDatabaseFixture))]
    public async Task Database_rejects_duplicate_versions_and_cross_tenant_parent_references()
    {
        string tenant = Tenant();
        var template = await database.RunAsync(tenant, service => service.CreateServiceTemplateAsync(
            new(null, new("Periodic service", IntervalDays: 30)), Ct));
        await RejectVersionAsync(tenant, 1);
        await RejectVersionAsync(Tenant(), 2);

        async Task RejectVersionAsync(string writerTenant, int version)
        {
            await using var write = database.Open(writerTenant);
            write.Db.Set<FleetServiceTemplateVersion>().Add(new()
            {
                TenantId = writerTenant,
                TemplateId = template.Id,
                Version = version,
                Name = "Independent row",
                IntervalDays = 30,
                Revision = 1,
                CreatedOnUtc = database.Clock.GetUtcNow()
            });
            await Should.ThrowAsync<DbUpdateException>(() => write.Db.SaveChangesAsync(Ct));
        }
    }
}
