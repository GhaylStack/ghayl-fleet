using GhaylFleet.Framework.Core.Domain;
using GhaylFleet.Modules.Chat.Contracts.v1.DTOs;

namespace GhaylFleet.Modules.Chat.Domain.Events;

public sealed record ChannelCreatedDomainEvent(
    Guid ChannelId,
    ChannelType Type,
    string? Name,
    string CreatedByUserId,
    Guid EventId,
    DateTimeOffset OccurredOnUtc) : DomainEvent(EventId, OccurredOnUtc);
