using GhaylFleet.Modules.Fleet.Data;
using Microsoft.EntityFrameworkCore.Design;

namespace Fleet.Tests;

/// <summary>Lets dotnet-ef use this executable to scaffold the central Fleet migration without booting the API.</summary>
public sealed class FleetMigrationFactory : IDesignTimeDbContextFactory<FleetDbContext>
{
    public FleetDbContext CreateDbContext(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return new FleetDbContextFactory().CreateDbContext(args);
    }
}
