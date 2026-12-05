using GhaylFleet.Modules.Fleet.Jobs;
using GhaylFleet.Modules.Fleet.Services;
using Hangfire;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace GhaylFleet.Modules.Fleet;

public sealed partial class FleetModule
{
    static partial void ConfigureAutomation(IHostApplicationBuilder builder)
    {
        builder.Services.AddScoped<FleetAutomationRunner>();
        builder.Services.AddTransient<FleetMaintenanceAutomationJob>();
    }

    static partial void RegisterAutomationJobs(IEndpointRouteBuilder endpoints)
    {
        endpoints.ServiceProvider.GetService<IRecurringJobManager>()?.AddOrUpdate<FleetMaintenanceAutomationJob>(
            FleetMaintenanceAutomationJob.RecurringJobId,
            job => job.RunAsync(CancellationToken.None),
            FleetMaintenanceAutomationJob.CronExpression,
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });
    }
}
