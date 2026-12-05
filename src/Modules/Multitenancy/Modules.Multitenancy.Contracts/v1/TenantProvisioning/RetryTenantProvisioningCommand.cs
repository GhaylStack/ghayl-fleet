using GhaylFleet.Modules.Multitenancy.Contracts.Dtos;
using Mediator;

namespace GhaylFleet.Modules.Multitenancy.Contracts.v1.TenantProvisioning;

public sealed record RetryTenantProvisioningCommand(string TenantId) : ICommand<TenantProvisioningStatusDto>;