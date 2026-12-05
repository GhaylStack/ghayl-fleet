using GhaylFleet.Modules.Multitenancy.Contracts.Dtos;
using Mediator;

namespace GhaylFleet.Modules.Multitenancy.Contracts.v1.GetTenantTheme;

public sealed record GetTenantThemeQuery : IQuery<TenantThemeDto>;