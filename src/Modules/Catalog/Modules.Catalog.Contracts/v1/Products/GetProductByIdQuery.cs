using GhaylFleet.Modules.Catalog.Contracts.Dtos;
using Mediator;

namespace GhaylFleet.Modules.Catalog.Contracts.v1.Products;

public sealed record GetProductByIdQuery(Guid ProductId) : IQuery<ProductDto>;
