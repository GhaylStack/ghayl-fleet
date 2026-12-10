using System.Text.Json;
using GhaylFleet.Framework.Shared.Auditing;
using GhaylFleet.Framework.Shared.Identity.Authorization;
using GhaylFleet.Modules.Fleet.Contracts;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace GhaylFleet.Modules.Fleet;

internal static partial class FleetEndpoints
{
    // Deliberately absent from MapFleetEndpoints. A qualified host must supply its
    // trusted resolver and verify redaction through every proxy and tracing layer.
    internal static void MapApprovedTripRouting(RouteGroupBuilder group, IFleetTripRouteApproval approval)
    {
        ArgumentNullException.ThrowIfNull(approval);
        group.MapPost("/trips/{id:guid}/route-preview",
                async (Guid id, HttpContext context, [FromServices] FleetService service,
                    [FromServices] FleetAccess access, CancellationToken ct) =>
                {
                    context.Response.Headers.CacheControl = "no-store";
                    await access.RequireCurrentPermissionAsync(FleetPermissions.Dispatch, ct).ConfigureAwait(false);
                    var request = await ReadRoutePreviewAsync(context.Request, ct).ConfigureAwait(false);
                    if (request is null) return Results.BadRequest();
                    var preview = await service.PreviewTripRouteAsync(id, request, approval, ct).ConfigureAwait(false);
                    return Results.Ok(preview);
                })
            .WithName("PreviewFleetTripRoute")
            .WithMetadata(new SensitiveHttpAuditAttribute())
            .RequirePermission(FleetPermissions.Dispatch);
    }

    private const int RouteBodyLimit = 8192;
    private static readonly JsonSerializerOptions RouteJson = new(JsonSerializerDefaults.Web)
    {
        AllowDuplicateProperties = false,
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.Strict
    };

    // Avoid automatic model-binding diagnostics that can contain a submitted value.
    internal static async Task<PreviewFleetTripRouteRequest?> ReadRoutePreviewAsync(HttpRequest request, CancellationToken ct)
    {
        if (!request.HasJsonContentType() || request.QueryString.HasValue || request.ContentLength > RouteBodyLimit)
            return null;

        var buffer = new byte[RouteBodyLimit + 1];
        int count = 0;
        while (count < buffer.Length)
        {
            int read = await request.Body.ReadAsync(buffer.AsMemory(count), ct).ConfigureAwait(false);
            if (read == 0) break;
            count += read;
        }

        if (count > RouteBodyLimit) return null;
        try
        {
            return JsonSerializer.Deserialize<PreviewFleetTripRouteRequest>(buffer.AsSpan(0, count), RouteJson);
        }
        catch (JsonException)
        {
            // Never propagate a parser exception containing a property name or value.
            return null;
        }
    }
}
