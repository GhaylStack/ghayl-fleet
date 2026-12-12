using Finbuckle.MultiTenant;
using Finbuckle.MultiTenant.Abstractions;
using GhaylFleet.Framework.Shared.Multitenancy;
using GhaylFleet.Modules.Fleet.Services;
using Hangfire;
using Microsoft.Extensions.DependencyInjection;

namespace GhaylFleet.Modules.Fleet.Jobs;

public sealed class FleetMaintenanceAutomationJob(IServiceScopeFactory scopes, TimeProvider clock)
{
    public const string RecurringJobId = "fleet-maintenance-rules";
    public const string CronExpression = "*/5 * * * *";

    [AutomaticRetry(Attempts = 3, DelaysInSeconds = [30, 120, 600])]
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<AppTenantInfo> tenants;
        using (var directory = scopes.CreateScope())
        {
            var store = directory.ServiceProvider.GetRequiredService<IMultiTenantStore<AppTenantInfo>>();
            tenants = (await store.GetAllAsync().ConfigureAwait(false)).MaterializeTenants();
        }
        var now = clock.GetUtcNow().UtcDateTime;
        List<Exception> failures = [];
        foreach (var tenant in tenants.Where(x => !string.IsNullOrWhiteSpace(x.Id)))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                scope.ServiceProvider.GetRequiredService<IMultiTenantContextSetter>().MultiTenantContext = new MultiTenantContext<AppTenantInfo>(tenant);
                var runner = scope.ServiceProvider.GetRequiredService<FleetAutomationRunner>();
                try
                {
                    await runner.ExpireAsync(tenant.Id, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    failures.Add(new InvalidOperationException($"Diagnostic expiry failed for tenant {tenant.Id}.", exception));
                }
                if (tenant.IsActive && tenant.ValidUpto > now)
                    await runner.RunAsync(tenant.Id, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // One unavailable database must not prevent the remaining tenants' rules.
                // Failing the job afterwards makes Hangfire retry and expose the failure.
                failures.Add(new InvalidOperationException($"Recurring maintenance failed for tenant {tenant.Id}.", exception));
            }
        }
        if (failures.Count != 0) throw new AggregateException(failures);
    }
}
