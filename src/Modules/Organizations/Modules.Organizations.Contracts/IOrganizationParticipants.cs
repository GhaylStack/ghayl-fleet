namespace GhaylFleet.Modules.Organizations.Contracts;

public sealed record ScopedOrganizationUnit(Guid Id, string Name, string? ArabicName);

public interface IOrganizationParticipants
{
    Task<IReadOnlyList<ScopedOrganizationUnit>> ListActiveUnitsAsync(string permission, CancellationToken cancellationToken = default);
    /// <summary>Fresh permission and current active unit scope, ordered and limited in the database.</summary>
    Task<IReadOnlyList<ScopedOrganizationUnit>> ListCurrentUnitsAsync(string permission, int take, CancellationToken cancellationToken = default);
    Task<bool> HasScopeAsync(Guid subject, Guid unitId, string permission, CancellationToken cancellationToken = default);
    /// <summary>
    /// Checks only the caller's live organization grant, including descendants, for an active unit.
    /// The caller must separately check the underlying permission and any unrestricted access.
    /// </summary>
    Task<bool> HasActiveUnitGrantAsync(Guid unitId, string permission, CancellationToken cancellationToken = default);
    /// <summary>Lists active units in the caller's live grants, independently of workspace-wide access.</summary>
    Task<IReadOnlyList<Guid>> ListActiveUnitGrantIdsAsync(string permission, CancellationToken cancellationToken = default);
    Task<bool> IsActiveMemberAsync(Guid subject, Guid unitId, CancellationToken cancellationToken = default);
    Task<bool> IsActiveUnitAsync(Guid unitId, CancellationToken cancellationToken = default);
}
