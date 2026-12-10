using System.Net;
using GhaylFleet.Framework.Core.Context;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Data;
using GhaylFleet.Modules.Fleet.Services;
using GhaylFleet.Modules.Identity.Contracts.Services;
using GhaylFleet.Modules.Organizations.Contracts;
using GhaylFleet.Modules.Organizations.Contracts.Authorization;
using Microsoft.AspNetCore.Http;
using NSubstitute;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetFuelCardAuthorityTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static FleetAccess Access(FleetDbContext db, IUserPermissionService permissions, IOrganizationParticipants units)
    {
        var caller = Substitute.For<ICurrentUser>();
        caller.IsAuthenticated().Returns(true);
        caller.GetTenant().Returns("design");
        caller.GetUserId().Returns(Guid.NewGuid());
        // Simulate stale positive answers for both Manage and AccessAll.
        permissions.HasPermissionAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        return new(db, caller, permissions, units, TimeProvider.System);
    }

    [Fact]
    public async Task Revoked_manage_denies_both_import_adapters_before_parsing_and_review_before_lookup()
    {
        await using var db = new FleetDbContextFactory().CreateDbContext([]);
        var permissions = Substitute.For<IUserPermissionService>();
        permissions.GetActivePermissionsAsync(Arg.Any<string>(), Ct)
            .Returns(new[] { OrganizationsPermissions.AccessAll, FleetPermissions.View });
        var access = Access(db, permissions, Substitute.For<IOrganizationParticipants>());
        var service = new FleetService(db, access, new FleetWriter(db, access, TimeProvider.System), TimeProvider.System);
        var request = new DefaultHttpContext().Request;
        request.ContentType = "application/json";
        await using var body = new MemoryStream([1, 2]);
        request.Body = body;
        await Should.ThrowAsync<ForbiddenException>(() => service.ImportFuelCardRequestAsync(request, true, Ct));
        body.Position.ShouldBe(0);
        await Should.ThrowAsync<ForbiddenException>(() => service.ImportFuelCardJsonAsync(ReadOnlyMemory<byte>.Empty, false, Ct));
        await Should.ThrowAsync<ForbiddenException>(() => service.GetFuelCardReviewAsync(Guid.NewGuid(), Ct));
        await permissions.DidNotReceiveWithAnyArgs().HasPermissionAsync(default!, default!, Ct);
    }

    [Fact]
    public async Task Current_owner_checks_are_distinct_and_shared_records_require_current_workspace_access()
    {
        await using var db = new FleetDbContextFactory().CreateDbContext([]);
        var permissions = Substitute.For<IUserPermissionService>();
        var units = Substitute.For<IOrganizationParticipants>();
        var access = Access(db, permissions, units);
        var owner = Guid.NewGuid();
        var other = Guid.NewGuid();
        permissions.GetActivePermissionsAsync(Arg.Any<string>(), Ct).Returns(new[] { FleetPermissions.Manage });
        units.HasActiveUnitGrantAsync(owner, FleetPermissions.Manage, Ct).Returns(true);
        await access.RequireCurrentSensitiveOwnersAsync([owner, owner], FleetPermissions.Manage, Ct);
        await units.Received(1).HasActiveUnitGrantAsync(owner, FleetPermissions.Manage, Ct);
        (await Should.ThrowAsync<CustomException>(() =>
            access.RequireCurrentSensitiveOwnersAsync([owner, other], FleetPermissions.Manage, Ct)))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Should.ThrowAsync<CustomException>(() =>
            access.RequireCurrentSensitiveOwnersAsync([null], FleetPermissions.Manage, Ct)))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        permissions.GetActivePermissionsAsync(Arg.Any<string>(), Ct)
            .Returns(new[] { FleetPermissions.Manage, OrganizationsPermissions.AccessAll });
        units.IsActiveUnitAsync(owner, Ct).Returns(true);
        await access.RequireCurrentSensitiveOwnersAsync([owner, null, owner, null], FleetPermissions.Manage, Ct);
        await units.Received(1).IsActiveUnitAsync(owner, Ct);
        (await Should.ThrowAsync<CustomException>(() =>
            access.RequireCurrentSensitiveOwnersAsync([other], FleetPermissions.Manage, Ct)))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await permissions.DidNotReceiveWithAnyArgs().HasPermissionAsync(default!, default!, Ct);
    }
}
