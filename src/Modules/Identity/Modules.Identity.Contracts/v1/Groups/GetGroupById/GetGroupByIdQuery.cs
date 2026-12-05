using GhaylFleet.Modules.Identity.Contracts.DTOs;
using Mediator;

namespace GhaylFleet.Modules.Identity.Contracts.v1.Groups.GetGroupById;

public sealed record GetGroupByIdQuery(Guid Id) : IQuery<GroupDto>;