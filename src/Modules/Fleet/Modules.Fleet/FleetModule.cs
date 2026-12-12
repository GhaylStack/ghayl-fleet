using Asp.Versioning;
using GhaylFleet.Framework.Persistence;
using GhaylFleet.Framework.Shared.Constants;
using GhaylFleet.Framework.Web.Modules;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Data;
using GhaylFleet.Modules.Fleet.Services;
using GhaylFleet.Modules.Organizations.Contracts;
using GhaylFleet.Modules.Reporting.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

[assembly: GhaylModule(typeof(GhaylFleet.Modules.Fleet.FleetModule), 940)]

namespace GhaylFleet.Modules.Fleet;

public sealed partial class FleetModule : IModule
{
    public void ConfigureServices(IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        PermissionConstants.Register(FleetPermissions.All);
        builder.Services.AddSingleton<IOrganizationScopePermissions, FleetScopePermissions>();
        builder.Services.AddHeroDbContext<FleetDbContext>();
        builder.Services.AddScoped<IDbInitializer, FleetDbInitializer>();
        builder.Services.AddScoped<FleetAccess>();
        builder.Services.AddScoped<FleetWriter>();
        builder.Services.AddScoped<FleetService>();
        builder.Services.AddScoped<IReportDataProvider, FleetSummaryReportProvider>();
        builder.Services.AddScoped<IReportDataProvider, FleetCostsReportProvider>();
        ConfigureAutomation(builder);
        ConfigureTripRouting(builder);
        builder.Services.AddHealthChecks().AddDbContextCheck<FleetDbContext>("db:fleet");
    }

    static partial void ConfigureAutomation(IHostApplicationBuilder builder);
    static partial void RegisterAutomationJobs(IEndpointRouteBuilder endpoints);

    public void ConfigureMiddleware(IApplicationBuilder app) { }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        var versions = endpoints.NewApiVersionSet().HasApiVersion(new ApiVersion(1)).ReportApiVersions().Build();
        var group = endpoints.MapGroup("api/v{version:apiVersion}/fleet")
            .WithTags("Fleet").WithApiVersionSet(versions).RequireAuthorization();
        group.MapFleetEndpoints();
        MapTripRouting(group, endpoints);
        RegisterAutomationJobs(endpoints);
    }
}

internal sealed class FleetScopePermissions : IOrganizationScopePermissions
{
    public IReadOnlyCollection<string> Permissions { get; } = FleetPermissions.All.Select(x => x.Name).ToArray();
}
