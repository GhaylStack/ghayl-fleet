using GhaylFleet.Framework.Shared.Auditing;
using GhaylFleet.Framework.Shared.Identity.Authorization;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace GhaylFleet.Modules.Fleet;

internal static partial class FleetEndpoints
{
    private static void MapMaintenanceTemplates(RouteGroupBuilder group)
    {
        var templates = group.MapGroup("/service-templates");
        templates.MapGet("", ([AsParameters] FleetListQuery query, FleetService service, CancellationToken ct) =>
                service.ListServiceTemplatesAsync(query, ct))
            .WithName("ListFleetServiceTemplates").RequirePermission(FleetPermissions.View);
        templates.MapGet("/{id:guid}", (Guid id, FleetService service, CancellationToken ct) =>
                service.GetServiceTemplateAsync(id, ct))
            .WithName("GetFleetServiceTemplate").RequirePermission(FleetPermissions.View);
        templates.MapGet("/{id:guid}/versions", (Guid id, [AsParameters] FleetListQuery query, FleetService service, CancellationToken ct) =>
                service.ListServiceTemplateVersionsAsync(id, query, ct))
            .WithName("ListFleetServiceTemplateVersions").RequirePermission(FleetPermissions.View);
        templates.MapGet("/{id:guid}/versions/{templateVersion:int:min(1)}", (Guid id, int templateVersion, FleetService service, CancellationToken ct) =>
                service.GetServiceTemplateVersionAsync(id, templateVersion, ct))
            .WithName("GetFleetServiceTemplateVersion").RequirePermission(FleetPermissions.View);
        templates.MapPost("", (CreateFleetServiceTemplateRequest request, FleetService service, CancellationToken ct) =>
                service.CreateServiceTemplateAsync(request, ct))
            .WithName("CreateFleetServiceTemplate").RequirePermission(FleetPermissions.Maintain);
        templates.MapPost("/{id:guid}/versions", (Guid id, PublishFleetServiceTemplateVersionRequest request, FleetService service, CancellationToken ct) =>
                service.PublishServiceTemplateVersionAsync(id, request, ct))
            .WithName("PublishFleetServiceTemplateVersion").RequirePermission(FleetPermissions.Maintain);

        var rules = group.MapGroup("/maintenance-rules");
        rules.MapPost("/{id:guid}/brief", async (Guid id, HttpContext context, FleetService service,
            Microsoft.Extensions.Configuration.IConfiguration configuration, CancellationToken ct) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                if (context.User.HasClaim(c => c.Type == GhaylFleet.Framework.Shared.Constants.ClaimConstants.ActorSubject))
                    return Results.Forbid();
                return Results.Ok(await service.BriefAsync(id, configuration, ct).ConfigureAwait(false));
            })
            .WithMetadata(new SensitiveHttpAuditAttribute())
            .WithName("SummarizeFleetMaintenance").RequirePermission(FleetPermissions.View);
        rules.MapGet("/{id:guid}/outlook", (Guid id, HttpContext context, FleetService service, CancellationToken ct) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                return service.GetMaintenanceOutlookAsync(id, ct);
            })
            .WithMetadata(new SensitiveHttpAuditAttribute())
            .WithName("GetFleetMaintenanceOutlook").RequirePermission(FleetPermissions.View);
        rules.MapPost("/from-template", (CreateFleetMaintenanceRuleFromTemplateRequest request, FleetService service, CancellationToken ct) =>
                service.CreateMaintenanceRuleFromTemplateAsync(request, ct))
            .WithName("CreateFleetMaintenanceRuleFromTemplate").RequirePermission(FleetPermissions.Maintain);
        rules.MapGet("/{id:guid}/template", (Guid id, FleetService service, CancellationToken ct) =>
                service.GetMaintenanceRuleTemplateBindingAsync(id, ct))
            .WithName("GetFleetMaintenanceRuleTemplateBinding").RequirePermission(FleetPermissions.View);
        rules.MapPost("/{id:guid}/template/apply", (Guid id, ApplyFleetMaintenanceRuleTemplateRequest request, FleetService service, CancellationToken ct) =>
                service.ApplyMaintenanceRuleTemplateAsync(id, request, ct))
            .WithName("ApplyFleetMaintenanceRuleTemplate").RequirePermission(FleetPermissions.Maintain);
        rules.MapPost("/{id:guid}/template/advance", (Guid id, AdvanceFleetMaintenanceRuleTemplateRequest request, FleetService service, CancellationToken ct) =>
                service.AdvanceMaintenanceRuleTemplateAsync(id, request, ct))
            .WithName("AdvanceFleetMaintenanceRuleTemplate").RequirePermission(FleetPermissions.Maintain);
        rules.MapPost("/{id:guid}/template/detach", (Guid id, DetachFleetMaintenanceRuleTemplateRequest request, FleetService service, CancellationToken ct) =>
                service.DetachMaintenanceRuleTemplateAsync(id, request, ct))
            .WithName("DetachFleetMaintenanceRuleTemplate").RequirePermission(FleetPermissions.Maintain);
    }
}
