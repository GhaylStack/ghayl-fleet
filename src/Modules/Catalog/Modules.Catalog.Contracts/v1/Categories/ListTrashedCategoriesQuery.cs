using GhaylFleet.Framework.Shared.Persistence;
using GhaylFleet.Modules.Catalog.Contracts.Dtos;
using Mediator;

namespace GhaylFleet.Modules.Catalog.Contracts.v1.Categories;

public sealed record ListTrashedCategoriesQuery(int PageNumber = 1, int PageSize = 20)
    : IQuery<PagedResponse<CategoryDto>>;
