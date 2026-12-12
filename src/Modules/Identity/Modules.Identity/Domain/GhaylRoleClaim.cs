using Microsoft.AspNetCore.Identity;

namespace GhaylFleet.Modules.Identity.Domain;

[GhaylFleet.Framework.Core.StoredName("FshRoleClaim")]
public class GhaylRoleClaim : IdentityRoleClaim<string>
{
    public string? CreatedBy { get; init; }
    public DateTimeOffset CreatedOn { get; init; }
}