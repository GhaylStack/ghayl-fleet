using FluentValidation;
using GhaylFleet.Framework.Core.Localization;
using GhaylFleet.Modules.Identity.Contracts.v1.Users.AdminConfirmEmail;
using Microsoft.Extensions.Localization;

namespace GhaylFleet.Modules.Identity.Features.v1.Users.AdminConfirmEmail;

public sealed class AdminConfirmEmailCommandValidator : AbstractValidator<AdminConfirmEmailCommand>
{
    public AdminConfirmEmailCommandValidator(IStringLocalizer<SharedResources> localizer)
    {
        RuleFor(x => x.UserId)
            .NotEmpty().WithMessage(_ => localizer["Validation.UserIdRequired"]);
    }
}
