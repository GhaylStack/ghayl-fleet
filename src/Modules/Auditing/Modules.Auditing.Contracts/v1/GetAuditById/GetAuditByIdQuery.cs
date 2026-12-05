using GhaylFleet.Modules.Auditing.Contracts.Dtos;
using Mediator;

namespace GhaylFleet.Modules.Auditing.Contracts.v1.GetAuditById;

public sealed record GetAuditByIdQuery(Guid Id) : IQuery<AuditDetailDto>;