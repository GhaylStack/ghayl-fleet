using GhaylFleet.Modules.Catalog.Contracts.Dtos;
using Mediator;

namespace GhaylFleet.Modules.Catalog.Contracts.v1.Categories;

public sealed record GetCategoryTreeQuery : IQuery<IReadOnlyList<CategoryTreeNodeDto>>;
