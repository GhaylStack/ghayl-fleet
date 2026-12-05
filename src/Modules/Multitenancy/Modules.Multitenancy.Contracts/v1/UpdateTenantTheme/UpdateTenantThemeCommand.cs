using GhaylFleet.Modules.Multitenancy.Contracts.Dtos;
using Mediator;

namespace GhaylFleet.Modules.Multitenancy.Contracts.v1.UpdateTenantTheme;

public sealed record UpdateTenantThemeCommand(TenantThemeDto Theme) : ICommand;