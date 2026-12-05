using Finbuckle.MultiTenant;
using Finbuckle.MultiTenant.Abstractions;
using GhaylFleet.Framework.Shared.Multitenancy;
using GhaylFleet.Framework.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace GhaylFleet.Modules.Fleet.Data;

/// <summary>Creates the Fleet model for explicit migration tooling without starting the application host.</summary>
public sealed class FleetDbContextFactory : IDesignTimeDbContextFactory<FleetDbContext>
{
    public FleetDbContext CreateDbContext(string[] args)
    {
        string connection = Environment.GetEnvironmentVariable("DatabaseOptions__ConnectionString")
            ?? "Host=localhost;Database=ghaylfleet_design;Username=postgres";
        var settings = new DatabaseOptions
        {
            Provider = "POSTGRESQL", ConnectionString = connection,
            MigrationsAssembly = "GhaylFleet.Migrations.PostgreSQL"
        };
        var options = new DbContextOptionsBuilder<FleetDbContext>()
            .UseNpgsql(connection, options => options.MigrationsAssembly(settings.MigrationsAssembly)).Options;
        return new FleetDbContext(new DesignTenantAccessor(), options, Options.Create(settings), new DesignEnvironment());
    }

    private sealed class DesignTenantAccessor : IMultiTenantContextAccessor<AppTenantInfo>
    {
        public IMultiTenantContext<AppTenantInfo> MultiTenantContext { get; } = new MultiTenantContext<AppTenantInfo>(new AppTenantInfo("design", "design"));
        IMultiTenantContext IMultiTenantContextAccessor.MultiTenantContext => MultiTenantContext;
    }

    private sealed class DesignEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "GhaylFleet.Migrations.PostgreSQL";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
