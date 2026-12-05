using GhaylFleet.Framework.Core.Domain;
using GhaylFleet.Modules.Files.Contracts.v1.DTOs;

namespace GhaylFleet.Modules.Files.Domain.Events;

public sealed record FileFinalizedDomainEvent(
    Guid FileAssetId,
    string OwnerType,
    Guid? OwnerId,
    FileAssetStatus FinalStatus,
    Guid EventId,
    DateTimeOffset OccurredOnUtc) : DomainEvent(EventId, OccurredOnUtc);
