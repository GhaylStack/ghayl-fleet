using Finbuckle.MultiTenant.Abstractions;
using GhaylFleet.Framework.Persistence.Context;
using GhaylFleet.Framework.Shared.Multitenancy;
using GhaylFleet.Framework.Shared.Persistence;
using GhaylFleet.Modules.Fleet.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace GhaylFleet.Modules.Fleet.Data;

public sealed partial class FleetDbContext(IMultiTenantContextAccessor<AppTenantInfo> accessor,
    DbContextOptions<FleetDbContext> options, IOptions<DatabaseOptions> settings, IHostEnvironment environment)
    : BaseDbContext(accessor, options, settings, environment)
{
    public const string Schema = "fleet";
    public DbSet<FleetVehicle> Vehicles => Set<FleetVehicle>();
    public DbSet<FleetDriver> Drivers => Set<FleetDriver>();
    public DbSet<FleetTrip> Trips => Set<FleetTrip>();
    public DbSet<FleetWorkOrder> WorkOrders => Set<FleetWorkOrder>();
    public DbSet<FleetInspection> Inspections => Set<FleetInspection>();
    public DbSet<FleetFuelEntry> FuelEntries => Set<FleetFuelEntry>();
    public DbSet<FleetPart> Parts => Set<FleetPart>();
    public DbSet<FleetStockMovement> StockMovements => Set<FleetStockMovement>();
    public DbSet<FleetServicePlan> ServicePlans => Set<FleetServicePlan>();
    public DbSet<FleetAssignment> Assignments => Set<FleetAssignment>();
    public DbSet<FleetActivity> Activity => Set<FleetActivity>();
    public DbSet<FleetSettings> Settings => Set<FleetSettings>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        ArgumentNullException.ThrowIfNull(optionsBuilder);
        base.OnConfiguring(optionsBuilder);
        // Base configuration may enable these in Development, including after
        // selecting a tenant-specific connection. Fleet stores private financial
        // evidence; do not put SQL parameter values or detailed read errors into logs.
        optionsBuilder.EnableSensitiveDataLogging(false);
        optionsBuilder.EnableDetailedErrors(false);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);
        Configure(modelBuilder.Entity<FleetVehicle>(), "Vehicles");
        Configure(modelBuilder.Entity<FleetDriver>(), "Drivers");
        Configure(modelBuilder.Entity<FleetTrip>(), "Trips");
        Configure(modelBuilder.Entity<FleetWorkOrder>(), "WorkOrders");
        Configure(modelBuilder.Entity<FleetInspection>(), "Inspections");
        Configure(modelBuilder.Entity<FleetFuelEntry>(), "FuelEntries");
        Configure(modelBuilder.Entity<FleetPart>(), "Parts");
        Configure(modelBuilder.Entity<FleetStockMovement>(), "StockMovements");
        Configure(modelBuilder.Entity<FleetServicePlan>(), "ServicePlans");
        Configure(modelBuilder.Entity<FleetAssignment>(), "Assignments");
        Configure(modelBuilder.Entity<FleetActivity>(), "Activity");
        Configure(modelBuilder.Entity<FleetSettings>(), "Settings");
        modelBuilder.Ignore<FleetRecord>();

        modelBuilder.Entity<FleetVehicle>().HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        modelBuilder.Entity<FleetVehicle>().HasIndex(x => new { x.TenantId, x.Registration }).IsUnique();
        modelBuilder.Entity<FleetDriver>().HasIndex(x => new { x.TenantId, x.LicenseNumber }).IsUnique();
        modelBuilder.Entity<FleetPart>().HasIndex(x => new { x.TenantId, x.Sku }).IsUnique();
        modelBuilder.Entity<FleetSettings>().HasIndex(x => x.TenantId).IsUnique();
        modelBuilder.Entity<FleetTrip>().HasIndex(x => new { x.TenantId, x.VehicleId, x.StartUtc, x.EndUtc });
        modelBuilder.Entity<FleetTrip>().HasIndex(x => new { x.TenantId, x.DriverId, x.StartUtc, x.EndUtc });
        modelBuilder.Entity<FleetTrip>().HasIndex(x => new { x.TenantId, x.Reference }).IsUnique();
        modelBuilder.Entity<FleetWorkOrder>().HasIndex(x => new { x.TenantId, x.Reference }).IsUnique();
        modelBuilder.Entity<FleetAssignment>().HasIndex(x => new { x.TenantId, x.VehicleId, x.StartUtc, x.EndUtc });
        modelBuilder.Entity<FleetActivity>().HasIndex(x => new { x.TenantId, x.EntityType, x.EntityId, x.CreatedOnUtc });
        modelBuilder.Entity<FleetInspection>().Property(x => x.ItemsJson).HasColumnType("jsonb");

        modelBuilder.Entity<FleetTrip>().HasOne<FleetVehicle>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.VehicleId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<FleetTrip>().HasOne<FleetDriver>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.DriverId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        VehicleReference<FleetWorkOrder>(modelBuilder);
        VehicleReference<FleetInspection>(modelBuilder);
        VehicleReference<FleetFuelEntry>(modelBuilder);
        VehicleReference<FleetServicePlan>(modelBuilder);
        VehicleReference<FleetAssignment>(modelBuilder);
        modelBuilder.Entity<FleetInspection>().HasOne<FleetWorkOrder>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.WorkOrderId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<FleetStockMovement>().HasOne<FleetPart>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.PartId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<FleetStockMovement>().HasOne<FleetWorkOrder>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.WorkOrderId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        ConfigureAutomation(modelBuilder);
        ConfigureFinance(modelBuilder);
        ConfigureFuelCards(modelBuilder);
        ConfigureCharging(modelBuilder);
        ConfigureServiceTemplates(modelBuilder);
        ConfigureMaintenanceRuleTemplates(modelBuilder);
        ConfigurePurchasing(modelBuilder);
        ConfigureOfflineInspections(modelBuilder);
        ConfigureDeviceMappings(modelBuilder);
        ConfigureStoredDiagnostics(modelBuilder);
        ConfigureTires(modelBuilder);
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                if (property.ClrType == typeof(decimal) || property.ClrType == typeof(decimal?))
                {
                    property.SetPrecision(18);
                    property.SetScale(3);
                }
            }
        }
        base.OnModelCreating(modelBuilder);
    }

    static partial void ConfigureAutomation(ModelBuilder modelBuilder);
    static partial void ConfigureFinance(ModelBuilder modelBuilder);
    static partial void ConfigureFuelCards(ModelBuilder modelBuilder);

    private static void Configure<T>(EntityTypeBuilder<T> entity, string table) where T : FleetRecord
    {
        entity.HasBaseType((Type?)null);
        entity.ToTable(table);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Id).ValueGeneratedNever();
        entity.Ignore(x => x.DomainEvents);
        entity.Property(x => x.TenantId).IsRequired().HasMaxLength(64);
        entity.Property(x => x.Revision).IsConcurrencyToken();
        entity.HasIndex(x => new { x.TenantId, x.UnitId });
    }

    private static void VehicleReference<T>(ModelBuilder modelBuilder) where T : FleetRecord =>
        modelBuilder.Entity<T>().HasOne<FleetVehicle>().WithMany()
            .HasForeignKey("TenantId", "VehicleId").HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
}
