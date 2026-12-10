namespace GhaylFleet.Modules.Identity.Contracts.Services;

/// <summary>
/// Service for user permission operations.
/// </summary>
public interface IUserPermissionService
{
    /// <summary>
    /// Gets all permissions for a user.
    /// </summary>
    Task<List<string>?> GetPermissionsAsync(string userId, CancellationToken cancellationToken);

    /// <summary>
    /// Checks if a user has a specific permission.
    /// </summary>
    Task<bool> HasPermissionAsync(string userId, string permission, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads effective permissions from the resolved tenant without the permission cache.
    /// Missing, inactive and locked accounts have no permissions.
    /// </summary>
    Task<IReadOnlyCollection<string>> GetActivePermissionsAsync(string userId, CancellationToken cancellationToken);

    /// <summary>
    /// Invalidates the permission cache for a user.
    /// </summary>
    Task InvalidatePermissionCacheAsync(string userId, CancellationToken cancellationToken);
}