namespace GhaylFleet.Modules.Identity.Contracts.Services;

public interface IMobileNotificationDelivery
{
    Task NotifyAsync(string tenantId, string userId, CancellationToken cancellationToken = default);
}