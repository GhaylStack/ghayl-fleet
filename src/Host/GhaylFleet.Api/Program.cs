using GhaylFleet.Framework.Shared.Auditing;
using GhaylFleet.Framework.Eventing;
using GhaylFleet.Framework.Web;
using GhaylFleet.Framework.Web.Modules;
using GhaylFleet.Modules.Auditing;
using GhaylFleet.Modules.Identity;
using GhaylFleet.Modules.Identity.Contracts.v1.Tokens.TokenGeneration;
using GhaylFleet.Modules.Identity.Features.v1.Tokens.TokenGeneration;
using GhaylFleet.Modules.Multitenancy;
using GhaylFleet.Modules.Multitenancy.Contracts.v1.GetTenantStatus;
using GhaylFleet.Modules.Webhooks;
using GhaylFleet.Modules.Billing;
using GhaylFleet.Modules.Catalog;
using GhaylFleet.Modules.Fleet;
using GhaylFleet.Modules.Organizations;
using GhaylFleet.Modules.Workflows;
using GhaylFleet.Modules.Reporting;
using GhaylFleet.Modules.Tickets;
using GhaylFleet.Modules.Multitenancy.Features.v1.GetTenantStatus;
using System.Reflection;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// Serialize enums as string names (reads still accept names or integers). [Flags] enums (AuditTag, BodyCapture)
// opt back to numeric via their own NumericEnumConverter since comma-joined flag strings break bitwise consumers. Frontends mirror this as string unions.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

if (builder.Environment.IsProduction())
{
    static void Require(IConfiguration config, string key)
    {
        if (string.IsNullOrWhiteSpace(config[key]))
        {
            throw new InvalidOperationException($"Missing required configuration '{key}' in Production.");
        }
    }

    var config = builder.Configuration;
    Require(config, "DatabaseOptions:ConnectionString");
    Require(config, "CachingOptions:Redis");
    Require(config, "JwtOptions:SigningKey");

    // Password-reset / confirmation links are built from this; without it those flows can only 500.
    // Absolute http(s) only: on Unix, Uri.TryCreate also accepts "/path" as a file:// URI.
    if (!Uri.TryCreate(config["FrontendOptions:DefaultOrigin"], UriKind.Absolute, out Uri? defaultOrigin)
        || (defaultOrigin.Scheme != Uri.UriSchemeHttp && defaultOrigin.Scheme != Uri.UriSchemeHttps))
    {
        throw new InvalidOperationException(
            "Missing required configuration 'FrontendOptions:DefaultOrigin' in Production: set it to your dashboard URL, e.g. \"https://app.example.com\".");
    }
}

builder.Services.AddMediator(o =>
{
    o.ServiceLifetime = ServiceLifetime.Scoped;
    o.Assemblies = [
        typeof(GenerateTokenCommand),
        typeof(GenerateTokenCommandHandler),
        typeof(GetTenantStatusQuery),
        typeof(GetTenantStatusQueryHandler),
        typeof(GhaylFleet.Modules.Auditing.Contracts.AuditEnvelope),
        typeof(GhaylFleet.Modules.Auditing.Persistence.AuditDbContext),
        typeof(GhaylFleet.Modules.Webhooks.Contracts.v1.CreateWebhookSubscription.CreateWebhookSubscriptionCommand),
        typeof(GhaylFleet.Modules.Webhooks.WebhooksModule),
        typeof(GhaylFleet.Modules.Billing.Contracts.BillingContractsMarker),
        typeof(GhaylFleet.Modules.Billing.BillingModule),
        typeof(GhaylFleet.Modules.Catalog.Contracts.CatalogContractsMarker),
        typeof(GhaylFleet.Modules.Organizations.Contracts.OrganizationsContractsMarker),
        typeof(GhaylFleet.Modules.Workflows.Contracts.WorkflowsContractsMarker),
        typeof(GhaylFleet.Modules.Reporting.Contracts.ReportingContractsMarker),
        typeof(GhaylFleet.Modules.Catalog.CatalogModule),
        typeof(GhaylFleet.Modules.Fleet.FleetModule),
        typeof(GhaylFleet.Modules.Organizations.OrganizationsModule),
        typeof(GhaylFleet.Modules.Workflows.WorkflowsModule),
        typeof(GhaylFleet.Modules.Reporting.ReportingModule),
        typeof(GhaylFleet.Modules.Tickets.Contracts.TicketsContractsMarker),
        typeof(GhaylFleet.Modules.Tickets.TicketsModule),
        typeof(GhaylFleet.Modules.Files.Contracts.v1.Commands.RequestUploadUrlCommand),
        typeof(GhaylFleet.Modules.Files.FilesModule),
        typeof(GhaylFleet.Modules.Chat.Contracts.v1.Commands.CreateChannelCommand),
        typeof(GhaylFleet.Modules.Chat.ChatModule),
        typeof(GhaylFleet.Modules.Notifications.Contracts.v1.Commands.MarkNotificationReadCommand),
        typeof(GhaylFleet.Modules.Notifications.NotificationsModule)];
});

var moduleAssemblies = new Assembly[]
{
    typeof(IdentityModule).Assembly,
    typeof(MultitenancyModule).Assembly,
    typeof(AuditingModule).Assembly,
    typeof(GhaylFleet.Modules.Files.FilesModule).Assembly,
    typeof(WebhooksModule).Assembly,
    typeof(BillingModule).Assembly,
    typeof(CatalogModule).Assembly,
    typeof(FleetModule).Assembly,
    typeof(OrganizationsModule).Assembly,
    typeof(WorkflowsModule).Assembly,
    typeof(ReportingModule).Assembly,
    typeof(TicketsModule).Assembly,
    typeof(GhaylFleet.Modules.Chat.ChatModule).Assembly,
    typeof(GhaylFleet.Modules.Notifications.NotificationsModule).Assembly,
};

builder.AddHeroPlatform(o =>
{
    o.EnableCaching = true;
    o.EnableMailing = true;
    o.EnableJobs = true;
    o.EnableQuotas = true;
    o.EnableSse = true;
    o.EnableRealtime = true;
});

// The transactional outbox is framework infrastructure with exactly one owner
// (EventingDbContext), so the host registers it once for every module (issue #1349).
builder.Services.AddEventingCore(builder.Configuration);

builder.AddModules(moduleAssemblies);

// Self-heal deployments carrying retired per-module `{module}-outbox-dispatcher` Hangfire recurring jobs
// (the outbox is now dispatched by OutboxDispatcherHostedService). No-op once the storage is clean.
builder.Services.AddHostedService<GhaylFleet.Api.OrphanedOutboxRecurringJobCleanupService>();

// Demo data is provisioned by the DbMigrator's `seed-demo` verb, not the API — the API never mutates data on startup.
// See src/Host/GhaylFleet.DbMigrator/README.md.

static bool IsReportRequest(PathString path)
{
    if (!path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase, out var rest) ||
        rest.Value is not { } versioned || !versioned.StartsWith("/v", StringComparison.OrdinalIgnoreCase))
        return false;
    int separator = versioned.IndexOf('/', 2, StringComparison.Ordinal);
    return separator > 2 && new PathString(versioned[separator..]).StartsWithSegments("/reports", StringComparison.OrdinalIgnoreCase);
}

var app = builder.Build();

app.Use(async (context, next) =>
{
    // Register before authorization, request binding and exception handling so rejections
    // and successful previews, unit lists and downloads all stay out of shared caches.
    if (IsReportRequest(context.Request.Path))
    {
        context.Response.OnStarting(static state =>
        {
            ((HttpResponse)state).Headers.CacheControl = "private, no-store";
            return Task.CompletedTask;
        }, context.Response);
    }
    if (!SensitiveHttpRequest.IsProtectedFleetPath(context.Request.Path))
    {
        await next(context);
        return;
    }

    context.Items[HttpContextItemKeys.SensitiveHttpAudit] = true;
    context.Response.OnStarting(static state =>
    {
        ((HttpResponse)state).Headers.CacheControl = "no-store";
        return Task.CompletedTask;
    }, context.Response);
    using var suppression = OpenTelemetry.SuppressInstrumentationScope.Begin();
    await next(context);
});

app.UseHeroMultiTenantDatabases();
app.UseHeroPlatform(p =>
{
    p.MapModules = true;
    p.ServeStaticFiles = true;
    p.UseQuotas = true;
    p.MapSseEndpoints = true;
    p.MapRealtime = true;
});

app.MapGet("/", () => Results.Ok(new { product = "Ghayl Fleet", status = "available", api = "/api/v1/fleet" }))
   .WithTags("GhaylFleet")
   .AllowAnonymous();
await app.RunAsync();
