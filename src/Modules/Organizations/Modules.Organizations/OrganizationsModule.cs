using GhaylFleet.Modules.Reporting.Contracts;
using GhaylFleet.Modules.Organizations.Reporting;
using GhaylFleet.Modules.Organizations.Features.v1.RevokeScopeGrant;
using GhaylFleet.Modules.Organizations.Features.v1.AddScopeGrant;
using GhaylFleet.Modules.Organizations.Features.v1.EndMembership;
using GhaylFleet.Modules.Organizations.Features.v1.AddMembership;
using GhaylFleet.Modules.Organizations.Features.v1.SetUnitActivity;
using GhaylFleet.Modules.Organizations.Features.v1.MoveUnit;
using GhaylFleet.Modules.Organizations.Features.v1.UpdateUnit;
using GhaylFleet.Modules.Organizations.Features.v1.CreateUnit;
using GhaylFleet.Modules.Organizations.Features.v1.SaveUnitType;
using GhaylFleet.Modules.Organizations.Features.v1.GetUnitHistory;
using GhaylFleet.Modules.Organizations.Features.v1.GetScopeGrants;
using GhaylFleet.Modules.Organizations.Features.v1.GetMemberships;
using GhaylFleet.Modules.Organizations.Features.v1.GetUnit;
using GhaylFleet.Modules.Organizations.Features.v1.GetUnitTree;
using GhaylFleet.Modules.Organizations.Features.v1.SearchUnits;
using GhaylFleet.Modules.Organizations.Features.v1.ListUnitTypes;
using GhaylFleet.Modules.Organizations.Features.v1.GetOrganizationCapabilities;
using Asp.Versioning;
using GhaylFleet.Framework.Persistence;
using GhaylFleet.Framework.Shared.Constants;
using GhaylFleet.Framework.Web.Modules;
using GhaylFleet.Modules.Organizations.Authorization;
using GhaylFleet.Modules.Organizations.Contracts;
using GhaylFleet.Modules.Organizations.Contracts.Authorization;
using GhaylFleet.Modules.Organizations.Data;
using GhaylFleet.Modules.Organizations.Features;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

[assembly: GhaylModule(typeof(GhaylFleet.Modules.Organizations.OrganizationsModule), 900)]

namespace GhaylFleet.Modules.Organizations;

public sealed class OrganizationsModule : IModule
{
    public void ConfigureServices(IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddScoped<IReportDirectoryScope, DirectoryScope>();
        PermissionConstants.Register(OrganizationsPermissions.All);
        builder.Services.AddHeroDbContext<OrganizationsDbContext>();
        builder.Services.AddScoped<IDbInitializer, OrganizationsDbInitializer>();
        builder.Services.AddScoped<OrganizationAccess>();
        builder.Services.AddScoped<IOrganizationAccess>(sp => sp.GetRequiredService<OrganizationAccess>());
        builder.Services.AddScoped<IOrganizationDuty>(sp => sp.GetRequiredService<OrganizationAccess>());
        builder.Services.AddScoped<IOrganizationParticipants>(sp => sp.GetRequiredService<OrganizationAccess>());
        builder.Services.AddScoped<OrganizationWriter>();
        builder.Services.AddHealthChecks().AddDbContextCheck<OrganizationsDbContext>("db:organizations");
    }

    public void ConfigureMiddleware(IApplicationBuilder app) { }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        var versionSet = endpoints.NewApiVersionSet().HasApiVersion(new ApiVersion(1)).ReportApiVersions().Build();
        var group = endpoints.MapGroup("api/v{version:apiVersion}/organizations")
            .WithTags("Organizations").WithApiVersionSet(versionSet).RequireAuthorization();

        group.MapGetOrganizationCapabilitiesEndpoint();
        group.MapListUnitTypesEndpoint();
        group.MapSearchUnitsEndpoint();
        group.MapGetUnitTreeEndpoint();
        group.MapGetUnitEndpoint();
        group.MapGetMembershipsEndpoint();
        group.MapGetScopeGrantsEndpoint();
        group.MapGetUnitHistoryEndpoint();
        group.MapSetUnitTypeEndpoint();
        group.MapCreateUnitEndpoint();
        group.MapUpdateUnitEndpoint();
        group.MapSetUnitParentEndpoint();
        group.MapSetUnitActivityEndpoint();
        group.MapAddMembershipEndpoint();
        group.MapEndMembershipEndpoint();
        group.MapAddScopeGrantEndpoint();
        group.MapRevokeScopeGrantEndpoint();
    }
}
