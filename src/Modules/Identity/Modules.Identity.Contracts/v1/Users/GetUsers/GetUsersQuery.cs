using GhaylFleet.Modules.Identity.Contracts.DTOs;
using Mediator;

namespace GhaylFleet.Modules.Identity.Contracts.v1.Users.GetUsers;

public sealed record GetUsersQuery : IQuery<List<UserDto>>;