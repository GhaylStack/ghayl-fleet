using Mediator;

namespace GhaylFleet.Modules.Multitenancy.Contracts.v1.CreateTenant;

public sealed record CreateTenantCommand(
    string Id,
    string Name,
    string? ConnectionString,
    string AdminEmail,
    string AdminPassword,
    string? Issuer,
    string? PlanKey = null) : ICommand<CreateTenantCommandResponse>;