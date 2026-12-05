using FluentValidation;
using GhaylFleet.Framework.Core.Localization;
using GhaylFleet.Framework.Web.Validation;
using GhaylFleet.Modules.Multitenancy.Contracts.v1.GetTenants;
using Microsoft.Extensions.Localization;

namespace GhaylFleet.Modules.Multitenancy.Features.v1.GetTenants;

public sealed class GetTenantsQueryValidator : AbstractValidator<GetTenantsQuery>
{
    public GetTenantsQueryValidator(IStringLocalizer<SharedResources> localizer)
    {
        Include(new PagedQueryValidator<GetTenantsQuery>(localizer));
    }
}