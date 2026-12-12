using GhaylFleet.Framework.Core.Localization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace GhaylFleet.Framework.Shared.Auditing;

public static class SensitiveHttpRequest
{
    private static readonly object SupportIdKey = new();

    // Audit middleware persists the marker when later middleware clears the endpoint.
    public static bool IsMarked(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return (context.Items.TryGetValue(HttpContextItemKeys.SensitiveHttpAudit, out var marker) && marker is true)
            || IsProtectedFleetPath(context.Request.Path)
            || context.GetEndpoint()?.Metadata.GetMetadata<SensitiveHttpAuditAttribute>() is not null
            || context.Features.Get<IExceptionHandlerFeature>()?.Endpoint?.Metadata
                .GetMetadata<SensitiveHttpAuditAttribute>() is not null;
    }

    // These reserved subtrees receive sensitive bodies or return sensitive evidence.
    // Evaluate before routing so early rejection and tracing use the same boundary.
    public static bool IsProtectedFleetPath(PathString path)
    {
        if (!path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase, out var remainder) ||
            remainder.Value is not { Length: > 3 } versioned ||
            !versioned.StartsWith("/v", StringComparison.OrdinalIgnoreCase))
            return false;

        int nextSegment = versioned.IndexOf('/', 2, StringComparison.Ordinal);
        if (nextSegment <= 2 ||
            !new PathString(versioned[nextSegment..]).StartsWithSegments("/fleet", StringComparison.OrdinalIgnoreCase, out var fleet))
            return false;

        return fleet.StartsWithSegments("/fuel-cards", StringComparison.OrdinalIgnoreCase)
            || fleet.StartsWithSegments("/devices", StringComparison.OrdinalIgnoreCase)
            || fleet.StartsWithSegments("/charging-events", StringComparison.OrdinalIgnoreCase)
            || fleet.StartsWithSegments("/inspections", StringComparison.OrdinalIgnoreCase)
            || fleet.StartsWithSegments("/work-orders", StringComparison.OrdinalIgnoreCase)
            || IsFleetCollectionAction(fleet, "/cost-summary/sources")
            || IsFleetCollectionAction(fleet, "/trips/route-coverage")
            || IsFleetCollectionAction(fleet, "/trips/calendar")
            || IsFleetCollectionAction(fleet, "/trips/availability")
            || IsFleetRecordAction(fleet, "/trips", "/route-preview")
            || IsFleetRecordAction(fleet, "/maintenance-rules", "/brief")
            || IsFleetRecordAction(fleet, "/maintenance-rules", "/outlook");
    }

    private static bool IsFleetCollectionAction(PathString fleet, string route) =>
        fleet.Value.AsSpan().TrimEnd('/').Equals(route, StringComparison.OrdinalIgnoreCase);

    private static bool IsFleetRecordAction(PathString fleet, PathString collection, string action)
    {
        if (!fleet.StartsWithSegments(collection, StringComparison.OrdinalIgnoreCase, out var remainder) ||
            remainder.Value is not { Length: > 1 } value)
            return false;

        var segments = value.AsSpan();
        int verb = segments[1..].IndexOf('/') + 1;
        return verb > 1 && segments[verb..].TrimEnd('/').Equals(action, StringComparison.OrdinalIgnoreCase);
    }

    public static string GetSupportId(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Items.TryGetValue(SupportIdKey, out var value) && value is string existingId)
        {
            return existingId;
        }

        var supportId = Guid.NewGuid().ToString("N");
        context.Items[SupportIdKey] = supportId;
        return supportId;
    }

    public static Task WriteTooManyRequestsAsync(HttpContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        const string code = "Error.RateLimited";
        var localizer = context.RequestServices?.GetService<IStringLocalizer<SharedResources>>();
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status429TooManyRequests,
            Type = "https://datatracker.ietf.org/doc/html/rfc6585#section-4",
            Title = localizer?[code].Value
        };
        problem.Extensions["code"] = code;
        problem.Extensions["traceId"] = GetSupportId(context);
        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        return context.Response.WriteAsJsonAsync(problem, options: null,
            contentType: "application/problem+json", cancellationToken: cancellationToken);
    }
}
