using Asp.Versioning;
using GhaylFleet.Framework.Persistence;
using GhaylFleet.Framework.Shared.Constants;
using GhaylFleet.Framework.Web.Modules;
using GhaylFleet.Modules.Files.Contracts;
using GhaylFleet.Modules.Organizations.Contracts;
using GhaylFleet.Modules.Workflows.Contracts;
using GhaylFleet.Modules.Workflows.Data;
using GhaylFleet.Modules.Workflows.Features;
using GhaylFleet.Modules.Workflows.Features.v1.SaveWorkflowVersion;
using GhaylFleet.Modules.Workflows.Features.v1.ActivateWorkflowVersion;
using GhaylFleet.Modules.Workflows.Features.v1.CreateWorkflowRequest;
using GhaylFleet.Modules.Workflows.Features.v1.ActOnWorkflow;
using GhaylFleet.Modules.Workflows.Features.v1.GrantWorkflowDelegation;
using GhaylFleet.Modules.Workflows.Features.v1.RevokeWorkflowDelegation;
using GhaylFleet.Modules.Workflows.Features.v1.AttachWorkflowFile;
using GhaylFleet.Modules.Workflows.Features.v1.ListWorkflowDefinitions;
using GhaylFleet.Modules.Workflows.Features.v1.ListMyWorkflowRequests;
using GhaylFleet.Modules.Workflows.Features.v1.ListWorkflowUnits;
using GhaylFleet.Modules.Workflows.Features.v1.ListWorkflowTasks;
using GhaylFleet.Modules.Workflows.Features.v1.GetWorkflowRequest;
using GhaylFleet.Modules.Workflows.Features.v1.ListWorkflowDelegations;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

[assembly: GhaylModule(typeof(GhaylFleet.Modules.Workflows.WorkflowsModule), 910)]

namespace GhaylFleet.Modules.Workflows;

public sealed class WorkflowsModule : IModule
{
    public void ConfigureServices(IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        PermissionConstants.Register(WorkflowPermissions.All);
        builder.Services.AddSingleton<IOrganizationScopePermissions, WorkflowScopePermissions>();
        builder.Services.AddScoped<IFileAccessPolicy, WorkflowFilePolicy>();
        builder.Services.AddHeroDbContext<WorkflowsDbContext>();
        builder.Services.AddScoped<IDbInitializer, WorkflowsDbInitializer>();
        builder.Services.AddScoped<WorkflowAccess>();
        builder.Services.AddScoped<WorkflowWriter>();
        builder.Services.AddHealthChecks().AddDbContextCheck<WorkflowsDbContext>("db:workflows");
    }

    public void ConfigureMiddleware(IApplicationBuilder app) { }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        var versions = endpoints.NewApiVersionSet().HasApiVersion(new ApiVersion(1)).ReportApiVersions().Build();
        var group = endpoints.MapGroup("api/v{version:apiVersion}/workflows")
            .WithTags("Workflows").WithApiVersionSet(versions).RequireAuthorization();
        group.MapCreateWorkflowVersionEndpoint();
        group.MapSetActiveWorkflowVersionEndpoint();
        group.MapCreateWorkflowRequestEndpoint();
        group.MapSetWorkflowDecisionEndpoint();
        group.MapCreateWorkflowDelegationEndpoint();
        group.MapDeleteWorkflowDelegationEndpoint();
        group.MapAddWorkflowFileEndpoint();
        group.MapListWorkflowDefinitionsEndpoint();
        group.MapListMyWorkflowRequestsEndpoint();
        group.MapListWorkflowTasksEndpoint();
        group.MapListWorkflowUnitsEndpoint();
        group.MapGetWorkflowRequestEndpoint();
        group.MapListWorkflowDelegationsEndpoint();
    }
}

internal sealed class WorkflowScopePermissions : IOrganizationScopePermissions
{
    public IReadOnlyCollection<string> Permissions { get; } = WorkflowPermissions.All.Select(p => p.Name).ToArray();
}
