using GhaylFleet.Modules.Tickets.Contracts.Dtos;
using Mediator;

namespace GhaylFleet.Modules.Tickets.Contracts.v1.Tickets;

public sealed record GetTicketByIdQuery(Guid TicketId) : IQuery<TicketDto>;
