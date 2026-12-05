using GhaylFleet.Modules.Identity.Contracts.Services;
using GhaylFleet.Framework.Eventing.Abstractions;
using GhaylFleet.Framework.Web.Realtime;
using GhaylFleet.Modules.Notifications.Data;
using GhaylFleet.Modules.Notifications.Domain;
using GhaylFleet.Modules.Tickets.Contracts.Events;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace GhaylFleet.Modules.Notifications.IntegrationEventHandlers;

public sealed class TicketSlaBreachedEventHandler(NotificationsDbContext db, IHubContext<AppHub> hub, IMobileNotificationDelivery? push = null)
    : IIntegrationEventHandler<TicketSlaBreachedEvent>
{
    public async Task HandleAsync(TicketSlaBreachedEvent @event, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(@event);
        var item = Notification.Create(@event.RecipientId.ToString(), "ticket.sla", "Ticket service deadline exceeded",
            @event.Target, $"/tickets/{@event.TicketId}", @event.Source,
            new { @event.TicketId, @event.Target, @event.DueAtUtc }, @event.Id);
        await NotificationDelivery.DeliverAsync(db, hub, @event.TenantId, item, ct, push).ConfigureAwait(false);
    }
}
