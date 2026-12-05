using GhaylFleet.Modules.Multitenancy.Contracts.Dtos;
using Mediator;

namespace GhaylFleet.Modules.Multitenancy.Contracts.v1.GetTenantMigrations;

public sealed record GetTenantMigrationsQuery : IQuery<IReadOnlyCollection<TenantMigrationStatusDto>>;