using GhaylFleet.Framework.Shared.Persistence;
using GhaylFleet.Modules.Webhooks.Contracts.Dtos;
using Mediator;

namespace GhaylFleet.Modules.Webhooks.Contracts.v1.GetWebhookDeliveries;

public sealed record GetWebhookDeliveriesQuery(Guid SubscriptionId, int PageNumber = 1, int PageSize = 10)
    : IQuery<PagedResponse<WebhookDeliveryDto>>;
