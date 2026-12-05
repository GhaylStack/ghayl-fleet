using GhaylFleet.Modules.Tickets.Contracts.Dtos;
using Mediator;

namespace GhaylFleet.Modules.Tickets.Contracts.v1.Tickets;

public sealed record CreateTicketCommand(
    string Title,
    string? Description = null,
    TicketPriority Priority = TicketPriority.Medium,
    Guid? AssignedToUserId = null,
    string? Category = null) : ICommand<Guid>;
