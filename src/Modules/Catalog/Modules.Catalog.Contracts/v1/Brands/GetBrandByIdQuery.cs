using GhaylFleet.Modules.Catalog.Contracts.Dtos;
using Mediator;

namespace GhaylFleet.Modules.Catalog.Contracts.v1.Brands;

public sealed record GetBrandByIdQuery(Guid BrandId) : IQuery<BrandDto>;
