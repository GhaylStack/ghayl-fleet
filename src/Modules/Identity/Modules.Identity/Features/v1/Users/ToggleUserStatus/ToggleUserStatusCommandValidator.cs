using FluentValidation;
using GhaylFleet.Framework.Core.Localization;
using GhaylFleet.Modules.Identity.Contracts.v1.Users.ToggleUserStatus;
using Microsoft.Extensions.Localization;

namespace GhaylFleet.Modules.Identity.Features.v1.Users.ToggleUserStatus;

public sealed class ToggleUserStatusCommandValidator : AbstractValidator<ToggleUserStatusCommand>
{
    public ToggleUserStatusCommandValidator(IStringLocalizer<SharedResources> localizer)
    {
        RuleFor(x => x.UserId)
            .NotEmpty().WithMessage(_ => localizer["Validation.UserIdRequired"]);
    }
}