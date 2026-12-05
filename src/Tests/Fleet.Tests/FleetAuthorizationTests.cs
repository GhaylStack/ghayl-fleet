using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetAuthorizationTests
{
    [Fact]
    public async Task Unit_lookup_uses_the_Fleet_operation_grant_without_organization_view()
    {
        await using var database = new FleetDatabaseFixture();
        Guid allowed = Guid.NewGuid();
        var units = await database.RunAsync("lookup-tenant", service => service.ListUnitsAsync(FleetPermissions.Manage, TestContext.Current.CancellationToken),
            [allowed], [FleetPermissions.View, FleetPermissions.Manage]);
        units.Select(x => x.Id).ShouldBe([allowed]);
        await Should.ThrowAsync<ForbiddenException>(() => database.RunAsync("lookup-tenant",
            service => service.ListUnitsAsync(FleetPermissions.Maintain, TestContext.Current.CancellationToken),
            [allowed], [FleetPermissions.View, FleetPermissions.Manage]));
        var invalid = await Should.ThrowAsync<CustomException>(() => database.RunAsync("lookup-tenant",
            service => service.ListUnitsAsync("Permissions.Users.View", TestContext.Current.CancellationToken), [allowed]));
        invalid.MessageKey.ShouldBe("Fleet.LookupPermissionInvalid");
    }
}
