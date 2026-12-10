using Finbuckle.MultiTenant;
using System.Diagnostics.CodeAnalysis;
using Finbuckle.MultiTenant.Abstractions;
using GhaylFleet.Framework.Core.Context;
using GhaylFleet.Framework.Shared.Multitenancy;
using GhaylFleet.Framework.Shared.Persistence;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Data;
using GhaylFleet.Modules.Fleet.Services;
using GhaylFleet.Modules.Identity.Contracts.Services;
using GhaylFleet.Modules.Organizations.Contracts;
using GhaylFleet.Modules.Organizations.Contracts.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Fleet.Tests;

[CollectionDefinition("fleet-postgres")]
public sealed class FleetPostgresDefinition : ICollectionFixture<FleetDatabaseFixture>;

public sealed class FleetDatabaseFixture : IAsyncLifetime
{
    public static bool Available => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("FLEET_TEST_CONNECTION"));
    internal FleetTestClock Clock { get; } = new();

    public async ValueTask InitializeAsync()
    {
        if (!Available) return;
        await using var session = Open("fleet-bootstrap");
        if (!session.Db.Database.GetMigrations().Any()) throw new InvalidOperationException("Fleet requires an explicit migration for its persistence tests.");
        await session.Db.Database.MigrateAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "The returned FleetTestSession owns the context and disposes it asynchronously; every caller awaits disposal.")]
    internal FleetTestSession Open(string tenant, Guid[]? units = null, string[]? permissions = null, string? callerTenant = null,
        IInterceptor? interceptor = null, bool enableSensitiveDiagnostics = false, Guid? actor = null, string[]? freshPermissions = null,
        TimeProvider? clock = null)
    {
        string connection = Environment.GetEnvironmentVariable("FLEET_TEST_CONNECTION") ?? "Host=127.0.0.1;Database=fleet_model;Username=fleet";
        var accessor = new FleetTenantAccessor(tenant);
        var optionsBuilder = new DbContextOptionsBuilder<FleetDbContext>()
            .UseNpgsql(connection, options => options.MigrationsAssembly("GhaylFleet.Migrations.PostgreSQL"));
        if (interceptor is not null) optionsBuilder.AddInterceptors(interceptor);
        if (enableSensitiveDiagnostics) optionsBuilder.EnableSensitiveDataLogging().EnableDetailedErrors();
        var options = optionsBuilder.Options;
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(Environments.Development);
        var db = new FleetDbContext(accessor, options, Options.Create(new DatabaseOptions
        {
            Provider = "POSTGRESQL", ConnectionString = connection, MigrationsAssembly = "GhaylFleet.Migrations.PostgreSQL"
        }), environment);
        var caller = Substitute.For<ICurrentUser>();
        caller.GetTenant().Returns(callerTenant ?? tenant);
        caller.IsAuthenticated().Returns(true);
        caller.GetUserId().Returns(actor ?? Guid.NewGuid());
        var permissionService = Substitute.For<IUserPermissionService>();
        permissionService.HasPermissionAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => call.ArgAt<string>(1) == OrganizationsPermissions.AccessAll
                ? units is null : permissions is null || permissions.Contains(call.ArgAt<string>(1), StringComparer.Ordinal));
        var activePermissions = new List<string>(permissions ?? [FleetPermissions.View, FleetPermissions.Manage, FleetPermissions.Maintain]);
        activePermissions.RemoveAll(x => x == OrganizationsPermissions.AccessAll);
        if (units is null) activePermissions.Add(OrganizationsPermissions.AccessAll);
        IReadOnlyCollection<string> current = freshPermissions is null ? activePermissions : freshPermissions;
        permissionService.GetActivePermissionsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(current);
        var organizations = Substitute.For<IOrganizationParticipants>();
        organizations.HasActiveUnitGrantAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => units is not null && units.Contains(call.ArgAt<Guid>(0)));
        organizations.ListActiveUnitGrantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>)(units ?? []));
        organizations.ListActiveUnitsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<ScopedOrganizationUnit>)(units ?? []).Select(x => new ScopedOrganizationUnit(x, "Unit", "وحدة")).ToArray());
        organizations.ListCurrentUnitsAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(call => (IReadOnlyList<ScopedOrganizationUnit>)(units ?? []).Take(call.ArgAt<int>(1))
                .Select(x => new ScopedOrganizationUnit(x, "Unit", "وحدة")).ToArray());
        organizations.IsActiveUnitAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(true);
        organizations.HasScopeAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => units is null || units.Contains(call.ArgAt<Guid>(1)));
        var time = clock ?? Clock;
        var access = new FleetAccess(db, caller, permissionService, organizations, time);
        var writer = new FleetWriter(db, access, time);
        return new FleetTestSession(db, new FleetService(db, access, writer, time));
    }

    internal async Task<T> RunAsync<T>(string tenant, Func<FleetService, Task<T>> action, Guid[]? units = null, string[]? permissions = null)
    {
        await using var session = Open(tenant, units, permissions);
        return await action(session.Service).ConfigureAwait(false);
    }
}

internal sealed class FleetTestSession(FleetDbContext db, FleetService service) : IAsyncDisposable
{
    internal FleetDbContext Db { get; } = db;
    internal FleetService Service { get; } = service;
    public ValueTask DisposeAsync() => Db.DisposeAsync();
}

internal sealed class FleetTestClock : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => new(2026, 12, 5, 9, 0, 0, TimeSpan.Zero);
}

internal sealed class FleetTenantAccessor(string tenant) : IMultiTenantContextAccessor<AppTenantInfo>
{
    public IMultiTenantContext<AppTenantInfo> MultiTenantContext { get; } =
        new MultiTenantContext<AppTenantInfo>(new AppTenantInfo(tenant, tenant));
    IMultiTenantContext IMultiTenantContextAccessor.MultiTenantContext => MultiTenantContext;
}
