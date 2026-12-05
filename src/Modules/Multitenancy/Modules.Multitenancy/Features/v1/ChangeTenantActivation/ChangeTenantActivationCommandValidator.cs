using FluentValidation;
using GhaylFleet.Modules.Multitenancy.Contracts.v1.ChangeTenantActivation;

namespace GhaylFleet.Modules.Multitenancy.Features.v1.ChangeTenantActivation;

internal sealed class ChangeTenantActivationCommandValidator : AbstractValidator<ChangeTenantActivationCommand>
{
    public ChangeTenantActivationCommandValidator() =>
       RuleFor(t => t.TenantId)
           .NotEmpty();
}