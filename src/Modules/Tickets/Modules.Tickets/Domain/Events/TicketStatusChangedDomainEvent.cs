using GhaylFleet.Framework.Core.Domain;
using GhaylFleet.Modules.Tickets.Contracts.Dtos;

namespace GhaylFleet.Modules.Tickets.Domain.Events;

public sealed record TicketStatusChangedDomainEvent(
    Guid TicketId,
    TicketStatus PreviousStatus,
    TicketStatus NewStatus,
    Guid EventId,
    DateTimeOffset OccurredOnUtc) : DomainEvent(EventId, OccurredOnUtc);
