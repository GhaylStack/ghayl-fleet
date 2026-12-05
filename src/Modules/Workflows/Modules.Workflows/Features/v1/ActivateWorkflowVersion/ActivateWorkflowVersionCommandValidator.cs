using FluentValidation;
using GhaylFleet.Modules.Workflows.Contracts.v1;

namespace GhaylFleet.Modules.Workflows.Features.v1.ActivateWorkflowVersion;

public sealed class ActivateWorkflowVersionCommandValidator : AbstractValidator<ActivateWorkflowVersionCommand>
{
    public ActivateWorkflowVersionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
