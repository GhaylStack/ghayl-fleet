using System.Net;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Domain;
using GhaylFleet.Modules.Fleet.Localization;
using GhaylFleet.Modules.Organizations.Contracts.Authorization;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Fleet.Services;

public sealed partial class FleetService
{
    public async Task<FleetPage<FleetServiceTemplateDto>> ListServiceTemplatesAsync(FleetListQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        var templates = await access.ScopeAsync(db.Set<FleetServiceTemplate>(), FleetPermissions.View, ct).ConfigureAwait(false);
        var versions = CurrentServiceTemplateVersions(templates);
        string search = Search(query);
        if (search.Length > 0) versions = versions.Where(x => EF.Functions.ILike(x.Name, search, "\\"));
        return await PageAsync(versions, query, ProjectServiceTemplate, ct).ConfigureAwait(false);
    }

    public async Task<FleetServiceTemplateDto> GetServiceTemplateAsync(Guid id, CancellationToken ct)
    {
        var templates = await access.ScopeAsync(db.Set<FleetServiceTemplate>(), FleetPermissions.View, ct).ConfigureAwait(false);
        var version = await CurrentServiceTemplateVersions(templates.Where(x => x.Id == id)).AsNoTracking()
            .SingleOrDefaultAsync(ct).ConfigureAwait(false) ?? throw FleetRules.Missing();
        return ProjectServiceTemplate(version);
    }

    public async Task<FleetServiceTemplateVersionDto> GetServiceTemplateVersionAsync(Guid id, int version, CancellationToken ct)
    {
        var template = await ServiceTemplateAsync(id, FleetPermissions.View, ct).ConfigureAwait(false);
        var row = await ServiceTemplateVersions(template).SingleOrDefaultAsync(x => x.Version == version, ct).ConfigureAwait(false)
            ?? throw FleetRules.Missing();
        return ProjectServiceTemplateVersion(row);
    }

    public async Task<FleetPage<FleetServiceTemplateVersionDto>> ListServiceTemplateVersionsAsync(
        Guid id, FleetListQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.Page is < 1 or > 1000000 || query.PageSize is < 1 or > 200)
            throw FleetRules.Invalid("Page must be positive and pageSize must be between 1 and 200.");
        var template = await ServiceTemplateAsync(id, FleetPermissions.View, ct).ConfigureAwait(false);
        var versions = ServiceTemplateVersions(template);
        int count = await versions.CountAsync(ct).ConfigureAwait(false);
        var rows = await versions.OrderByDescending(x => x.Version)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(ct).ConfigureAwait(false);
        return new(rows.Select(ProjectServiceTemplateVersion).ToArray(), count, query.Page, query.PageSize);
    }

    public Task<FleetServiceTemplateDto> CreateServiceTemplateAsync(CreateFleetServiceTemplateRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var definition = ValidateServiceTemplateDefinition(request.Definition);
        return writer.WriteAsync(async () =>
        {
            await RequireServiceTemplateOwnerAsync(request.UnitId, ct).ConfigureAwait(false);
            var template = writer.New(new FleetServiceTemplate(request.UnitId));
            db.Set<FleetServiceTemplate>().Add(template);
            var version = AppendServiceTemplateVersion(template, definition);
            writer.Record(template, "service-template", "created", version.Name);
            return ProjectServiceTemplate(version);
        }, ct);
    }

    public Task<FleetServiceTemplateDto> PublishServiceTemplateVersionAsync(
        Guid id, PublishFleetServiceTemplateVersionRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var definition = ValidateServiceTemplateDefinition(request.Definition);
        return writer.WriteAsync(async () =>
        {
            var template = await ServiceTemplateAsync(id, FleetPermissions.Maintain, ct).ConfigureAwait(false);
            await RequireServiceTemplateOwnerAsync(template.UnitId, ct).ConfigureAwait(false);
            FleetRules.Revision(template.Revision, request.Revision);
            writer.Changed(template);
            var version = AppendServiceTemplateVersion(template, definition);
            writer.Record(template, "service-template", "published", version.Name);
            return ProjectServiceTemplate(version);
        }, ct);
    }

    private async Task RequireServiceTemplateOwnerAsync(Guid? unitId, CancellationToken ct)
    {
        // A vehicle assignment never grants access to its owner's template library.
        await access.UnitAsync(unitId, FleetPermissions.Maintain, ct).ConfigureAwait(false);
        if (unitId is null)
            await access.RequireAsync(OrganizationsPermissions.AccessAll, ct).ConfigureAwait(false);
    }

    private async Task<FleetServiceTemplate> ServiceTemplateAsync(Guid id, string permission, CancellationToken ct) =>
        await (await access.ScopeAsync(db.Set<FleetServiceTemplate>(), permission, ct).ConfigureAwait(false))
            .SingleOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false) ?? throw FleetRules.Missing();

    private IQueryable<FleetServiceTemplateVersion> CurrentServiceTemplateVersions(IQueryable<FleetServiceTemplate> templates) =>
        // Publishing is the only mutation of the root, so its revision is the current version.
        from template in templates
        join version in db.Set<FleetServiceTemplateVersion>()
            on new { template.TenantId, TemplateId = template.Id, Version = template.Revision }
            equals new { version.TenantId, version.TemplateId, version.Version }
        select version;

    private IQueryable<FleetServiceTemplateVersion> ServiceTemplateVersions(FleetServiceTemplate template) =>
        db.Set<FleetServiceTemplateVersion>().AsNoTracking()
            .Where(x => x.TenantId == template.TenantId && x.TemplateId == template.Id && x.Version <= template.Revision);

    private FleetServiceTemplateVersion AppendServiceTemplateVersion(
        FleetServiceTemplate template, FleetServiceTemplateDefinition definition)
    {
        var version = writer.New(new FleetServiceTemplateVersion
        {
            TemplateId = template.Id,
            UnitId = template.UnitId,
            Version = template.Revision,
            Name = definition.Name,
            IntervalDays = definition.IntervalDays,
            IntervalKm = definition.IntervalKm,
            IntervalEngineHours = definition.IntervalEngineHours,
            Priority = definition.Priority,
            BlocksOperation = definition.BlocksOperation
        });
        db.Set<FleetServiceTemplateVersion>().Add(version);
        return version;
    }

    private static FleetServiceTemplateDefinition ValidateServiceTemplateDefinition(FleetServiceTemplateDefinition? definition)
    {
        if (definition is null)
            throw FleetRules.Invalid("A maintenance rule definition is required.")
                .Localized<FleetResources>("Fleet.Required", FleetField.MaintenanceRuleName, 200);
        string name = FleetRules.Required(definition.Name, "Maintenance rule name", 200);
        string priority = FleetRules.Choice(definition.Priority, "priority", "low", "normal", "high", "critical");
        if (definition.IntervalDays is null && definition.IntervalKm is null && definition.IntervalEngineHours is null)
            throw new CustomException("Set at least one positive recurrence interval.", (IEnumerable<string>?)null, HttpStatusCode.BadRequest)
                .Localized<FleetResources>("Fleet.AutomationIntervalRequired");
        if (definition.IntervalDays is < 1 or > 36500)
            throw new CustomException("The recurrence interval must be between 1 and 36,500 days.", (IEnumerable<string>?)null, HttpStatusCode.BadRequest)
                .Localized<FleetResources>("Fleet.AutomationDaysRange");
        if (definition.IntervalKm is { } km) FleetRules.Positive(km, "Distance interval", 100000000);
        if (definition.IntervalEngineHours is { } hours) FleetRules.Positive(hours, "Engine hours interval", 10000000);
        return definition with { Name = name, Priority = priority };
    }

    private static FleetServiceTemplateDto ProjectServiceTemplate(FleetServiceTemplateVersion version) =>
        new(version.TemplateId, version.UnitId, version.Version, ProjectServiceTemplateVersion(version));

    private static FleetServiceTemplateVersionDto ProjectServiceTemplateVersion(FleetServiceTemplateVersion version) =>
        new(version.TemplateId, version.Version,
            new(version.Name, version.IntervalDays, version.IntervalKm, version.IntervalEngineHours, version.Priority, version.BlocksOperation),
            version.CreatedOnUtc);
}
