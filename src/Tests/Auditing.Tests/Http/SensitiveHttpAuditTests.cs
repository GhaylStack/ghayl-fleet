using System.Text;
using GhaylFleet.Framework.Shared.Auditing;
using GhaylFleet.Modules.Auditing;
using GhaylFleet.Modules.Auditing.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Auditing.Tests.Http;

// Audit.Configure uses process-wide state. Keep these tests isolated from
// other collections, and restore the default publisher/serializer on exit.
[CollectionDefinition("Sensitive HTTP audit", DisableParallelization = true)]
public sealed class SensitiveHttpAuditDefinition { }

[Collection("Sensitive HTTP audit")]
public sealed class SensitiveHttpAuditTests
{
    private const string Marker = "synthetic-private-value";
    private const string EndpointName = "FleetFuelCardImport";

    [Theory]
    [InlineData(200, "application/json")]
    [InlineData(400, "application/json")]
    [InlineData(401, "application/json")]
    [InlineData(403, "application/json")]
    [InlineData(429, "text/event-stream")]
    public async Task Sensitive_activity_never_reads_or_buffers_bodies(int status, string accept)
    {
        var publisher = new CapturingPublisher();
        var previousPublisher = Audit.Publisher;
        var previousSerializer = Audit.Serializer;
        Audit.Configure(publisher);
        try
        {
            var ctx = Context(accept);
            using var request = new MemoryStream(Encoding.UTF8.GetBytes(Marker));
            using var response = new MemoryStream();
            ctx.Request.Body = request;
            ctx.Response.Body = response;

            var middleware = new AuditHttpMiddleware(async c =>
            {
                c.Request.Body.ShouldBeSameAs(request);
                request.Position.ShouldBe(0);
                c.Response.Body.ShouldBeSameAs(response);
                c.Items[HttpContextItemKeys.SensitiveHttpAudit].ShouldBe(true);
                c.Response.StatusCode = status;
                if (status == 429) c.Items[HttpContextItemKeys.QuotaRejected] = true;
                await c.Response.WriteAsync(Marker, TestContext.Current.CancellationToken);
            }, new AuditHttpOptions(), publisher);

            await middleware.InvokeAsync(ctx);

            request.Position.ShouldBe(0);
            ctx.Response.Body.ShouldBeSameAs(response);
            Encoding.UTF8.GetString(response.ToArray()).ShouldBe(Marker);
            var envelope = publisher.Events.Single();
            var payload = envelope.Payload.ShouldBeOfType<ActivityEventPayload>();
            payload.Name.ShouldBe(EndpointName);
            payload.StatusCode.ShouldBe(status);
            payload.Captured.ShouldBe(BodyCapture.None);
            payload.RequestPreview.ShouldBeNull();
            payload.ResponsePreview.ShouldBeNull();
            payload.RequestSize.ShouldBe(0);
            payload.ResponseSize.ShouldBe(0);
            envelope.Source.ShouldBe(EndpointName);
            envelope.TenantId.ShouldBeNull();
            envelope.UserId.ShouldBeNull();
            envelope.TraceId.ShouldBe(SensitiveHttpRequest.GetSupportId(ctx));
            envelope.SpanId.ShouldBeNull();
            envelope.Tags.HasFlag(AuditTag.SensitiveMetadataOnly).ShouldBeTrue();
            envelope.Tags.HasFlag(AuditTag.OutOfQuota).ShouldBe(status == 429);
        }
        finally
        {
            Audit.Configure(previousPublisher, previousSerializer);
        }
    }

    [Fact]
    public async Task Sensitive_exception_keeps_type_but_excludes_unverified_scope_and_raw_details()
    {
        var publisher = new CapturingPublisher();
        var previousPublisher = Audit.Publisher;
        var previousSerializer = Audit.Serializer;
        Audit.Configure(publisher);
        try
        {
            var ctx = Context("text/event-stream");
            var failure = new InvalidOperationException(Marker, new FormatException(Marker));
            failure.Data["private"] = Marker;
            using var response = new MemoryStream();
            ctx.Response.Body = response;
            var middleware = new AuditHttpMiddleware(c =>
            {
                // Error processing may clear routing metadata.
                c.SetEndpoint(null);
                return Task.FromException(failure);
            }, new AuditHttpOptions(), publisher);

            var thrown = await Should.ThrowAsync<InvalidOperationException>(() => middleware.InvokeAsync(ctx));
            thrown.ShouldBeSameAs(failure);
            ctx.Response.Body.ShouldBeSameAs(response);
            ctx.Items[HttpContextItemKeys.SensitiveHttpAudit].ShouldBe(true);
            var envelope = publisher.Events.Single();
            var payload = envelope.Payload.ShouldBeOfType<ExceptionEventPayload>();
            payload.ExceptionType.ShouldBe(typeof(InvalidOperationException).FullName);
            payload.Message.ShouldBe("[redacted]");
            payload.Data.ShouldBeNull();
            payload.StackTop.ShouldBeEmpty();
            payload.RouteOrLocation.ShouldBe(EndpointName);
            envelope.Source.ShouldBe(EndpointName);
            envelope.TenantId.ShouldBeNull();
            envelope.UserId.ShouldBeNull();
            envelope.TraceId.ShouldBe(SensitiveHttpRequest.GetSupportId(ctx));
            envelope.SpanId.ShouldBeNull();
            envelope.Tags.HasFlag(AuditTag.SensitiveMetadataOnly).ShouldBeTrue();
            envelope.Severity.ShouldBe(AuditSeverity.Error);
        }
        finally
        {
            Audit.Configure(previousPublisher, previousSerializer);
        }
    }

    private static DefaultHttpContext Context(string accept)
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Path = "/api/v1/fleet/" + Marker;
        ctx.Request.QueryString = new QueryString("?reference=" + Marker);
        ctx.Request.ContentType = "application/json";
        ctx.Request.Headers.Accept = accept;
        ctx.SetEndpoint(new Endpoint(null,
            new EndpointMetadataCollection(new SensitiveHttpAuditAttribute(), new EndpointNameMetadata(EndpointName)),
            EndpointName));
        return ctx;
    }

    private sealed class CapturingPublisher : IAuditPublisher
    {
        public List<IAuditEvent> Events { get; } = [];
        public IAuditScope CurrentScope { get; } = new DefaultAuditScope(
            "tenant-test", "user-test", null, null, null, null, null, null, AuditTag.None);

        public ValueTask PublishAsync(IAuditEvent auditEvent, CancellationToken ct = default)
        {
            Events.Add(auditEvent);
            return ValueTask.CompletedTask;
        }
    }
}
