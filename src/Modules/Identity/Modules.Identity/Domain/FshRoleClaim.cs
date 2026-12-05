using Microsoft.AspNetCore.Identity;

namespace GhaylFleet.Modules.Identity.Domain;

public class FshRoleClaim : IdentityRoleClaim<string>
{
    public string? CreatedBy { get; init; }
    public DateTimeOffset CreatedOn { get; init; }
}