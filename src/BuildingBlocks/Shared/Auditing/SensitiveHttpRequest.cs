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
            || context.GetEndpoint()?.Metadata.GetMetadata<SensitiveHttpAuditAttribute>() is not null
            || context.Features.Get<IExceptionHandlerFeature>()?.Endpoint?.Metadata
                .GetMetadata<SensitiveHttpAuditAttribute>() is not null;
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
