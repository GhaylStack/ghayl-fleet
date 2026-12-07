using GhaylFleet.Framework.Shared.Auditing;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;

namespace GhaylFleet.Framework.Web.Exceptions;

internal static class SensitiveHttpRequest
{
    // Audit middleware persists a flag before invoking downstream handlers.
    // Also check the current and original error endpoint when routing metadata
    // is available but audit middleware was not reached.
    internal static bool IsMarked(HttpContext context) =>
        (context.Items.TryGetValue(HttpContextItemKeys.SensitiveHttpAudit, out var marker) && marker is true)
        || context.GetEndpoint()?.Metadata.GetMetadata<SensitiveHttpAuditAttribute>() is not null
        || context.Features.Get<IExceptionHandlerFeature>()?.Endpoint?.Metadata
            .GetMetadata<SensitiveHttpAuditAttribute>() is not null;
}
