using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Framework.Tests.Localization;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Framework.Shared.Auditing;
using GhaylFleet.Framework.Web.Exceptions;
using GhaylFleet.Framework.Web.Observability.Logging.Serilog;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Serilog.Core;
using Serilog.Events;
using Serilog.Parsing;

namespace Framework.Tests.Web;

public sealed class SensitiveHttpExceptionTests
{
    [Fact]
    public async Task LimitedResponsePreservesRetryAfterAndUsesServerSupportId()
    {
        var context = new DefaultHttpContext { TraceIdentifier = "request-id" };
        await using var body = new MemoryStream();
        context.Response.Body = body;
        context.Response.Headers.RetryAfter = "30";

        await SensitiveHttpRequest.WriteTooManyRequestsAsync(context, TestContext.Current.CancellationToken);

        context.Response.StatusCode.ShouldBe(StatusCodes.Status429TooManyRequests);
        context.Response.Headers.RetryAfter.ToString().ShouldBe("30");
        using var json = JsonDocument.Parse(body.ToArray());
        json.RootElement.GetProperty("code").GetString().ShouldBe("Error.RateLimited");
        var supportId = json.RootElement.GetProperty("traceId").GetString();
        supportId.ShouldBe(SensitiveHttpRequest.GetSupportId(context));
        Guid.TryParseExact(supportId, "N", out _).ShouldBeTrue();
    }

    private const string Marker = "synthetic-private-value";
    private static Endpoint MarkedEndpoint() => new(null,
        new EndpointMetadataCollection(new SensitiveHttpAuditAttribute()), "Fuel import");

    [Theory]
    [InlineData(400, "en-US", "Bad Request")]
    [InlineData(409, "ar-OM", "تعارض")]
    [InlineData(413, "ar-OM", "تعذر معالجة الطلب")]
    [InlineData(500, "en-US", "An unexpected error occurred")]
    public async Task Marked_failure_preserves_status_but_never_raw_detail(int status, string culture, string title)
    {
        var context = new DefaultHttpContext();
        context.Items[HttpContextItemKeys.SensitiveHttpAudit] = true;
        context.Request.Path = "/api/fleet/" + Marker;
        context.Request.QueryString = new QueryString("?ref=" + Marker);
        context.Request.Headers["X-Correlation-ID"] = Marker;
        context.TraceIdentifier = Marker;
        context.Features.Set<IRequestCultureFeature>(new RequestCultureFeature(new RequestCulture(culture), null));
        using var body = new MemoryStream();
        context.Response.Body = body;

        Exception failure = status switch
        {
            413 => new BadHttpRequestException(Marker, status),
            500 => new InvalidOperationException(Marker, new FormatException(Marker)),
            _ => new CustomException(Marker, errors: [Marker], (HttpStatusCode)status)
                .Localized("Error.Unauthorized", Marker)
        };
        failure.Data["private"] = Marker;
        var logger = Substitute.For<ILogger<GlobalExceptionHandler>>();
        var handler = new GlobalExceptionHandler(logger, SharedResourcesLocalizerFactory.Create(),
            SharedResourcesLocalizerFactory.CreateFactory());

        var handled = await handler.TryHandleAsync(context, failure, TestContext.Current.CancellationToken);

        handled.ShouldBeTrue();
        context.Response.StatusCode.ShouldBe(status);
        context.Response.Headers.ContentLanguage.ToString().ShouldBe(culture);
        var json = Encoding.UTF8.GetString(body.ToArray());
        json.ShouldNotContain(Marker);
        using var parsed = JsonDocument.Parse(json);
        var root = parsed.RootElement;
        root.GetProperty("title").GetString().ShouldBe(title);
        root.GetProperty("status").GetInt32().ShouldBe(status);
        root.TryGetProperty("errors", out _).ShouldBeFalse();
        root.TryGetProperty("correlationId", out _).ShouldBeFalse();
        root.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
        var call = logger.ReceivedCalls().Single(x => x.GetMethodInfo().Name == "Log");
        var args = call.GetArguments();
        args[3].ShouldBeNull(); // ILogger.Log exception parameter
        args[2]!.ToString()!.ShouldNotContain(Marker);
        args[2]!.ToString()!.ShouldContain(root.GetProperty("traceId").GetString()!);
    }

    [Fact]
    public void Sensitivity_survives_original_endpoint_metadata_and_flag()
    {
        var ctx = new DefaultHttpContext();
        SensitiveHttpRequest.IsMarked(ctx).ShouldBeFalse();
        ctx.SetEndpoint(MarkedEndpoint());
        SensitiveHttpRequest.IsMarked(ctx).ShouldBeTrue();
        ctx.SetEndpoint(null);
        ctx.Features.Set<IExceptionHandlerFeature>(new ExceptionHandlerFeature
        {
            Endpoint = MarkedEndpoint(),
            Error = new InvalidOperationException(Marker),
            Path = "/" + Marker
        });
        SensitiveHttpRequest.IsMarked(ctx).ShouldBeTrue();
        ctx.Features.Set<IExceptionHandlerFeature>(null);
        ctx.Items[HttpContextItemKeys.SensitiveHttpAudit] = true;
        SensitiveHttpRequest.IsMarked(ctx).ShouldBeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Request_enricher_does_not_add_sensitive_fields_for_marked_requests(bool sensitive)
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Method = "POST";
        ctx.Request.Path = "/" + Marker;
        ctx.Request.Headers.UserAgent = Marker;
        if (sensitive) ctx.SetEndpoint(MarkedEndpoint());
        var enricher = new HttpRequestContextEnricher(new HttpContextAccessor { HttpContext = ctx });
        try
        {
            var log = new LogEvent(DateTimeOffset.UtcNow, LogEventLevel.Error, null,
                new MessageTemplateParser().Parse("safe test"), []);
            var factory = Substitute.For<ILogEventPropertyFactory>();
            factory.CreateProperty(Arg.Any<string>(), Arg.Any<object>(), Arg.Any<bool>())
                .Returns(call => new LogEventProperty(call.ArgAt<string>(0), new ScalarValue(call.ArgAt<object>(1))));
            enricher.Enrich(log, factory);
            log.Properties.ContainsKey("RequestPath").ShouldBe(!sensitive);
            log.Properties.ContainsKey("UserAgent").ShouldBe(!sensitive);
        }
        finally
        {
            // HttpContextAccessor uses AsyncLocal state.
            new HttpContextAccessor().HttpContext = null;
        }
    }
    [Theory]
    [InlineData("/api/v1/fleet/fuel-cards", true)]
    [InlineData("/api/v1/fleet/trips/04cf2df2-b886-4838-bf98-ded6d33b1dd5/route-preview", true)]
    [InlineData("/API/V1/FLEET/TRIPS/unmatched/ROUTE-PREVIEW/", true)]
    [InlineData("/api/v1/fleet/trips/04cf2df2-b886-4838-bf98-ded6d33b1dd5", false)]
    [InlineData("/api/v1/fleet/trips/04cf2df2-b886-4838-bf98-ded6d33b1dd5/route-preview-history", false)]
    [InlineData("/api/v1/fleet/maintenance-rules/04cf2df2-b886-4838-bf98-ded6d33b1dd5/outlook", true)]
    [InlineData("/api/v1/fleet/charging-events/import/validate", true)]
    [InlineData("/api/v1/fleet/trips/calendar", true)]
    [InlineData("/API/v1/FLEET/TRIPS/Availability/", true)]
    [InlineData("/api/v1/fleet/trips/calendar-feed", false)]
    [InlineData("/api/v1/fleet/maintenance-rules/04cf2df2-b886-4838-bf98-ded6d33b1dd5/outlook-history", false)]
    [InlineData("/Api/V1.0/Fleet/Fuel-Cards/import", true)]
    [InlineData("/api/v1/fleet/inspections/offline-grants/example", true)]
    [InlineData("/api/v1/fleet/inspections/offline-submissions/", true)]
    [InlineData("/api/v1/fleet/inspections", true)]
    [InlineData("/api/v1/fleet/work-orders", true)]
    [InlineData("/api/v1/fleet/work-order-templates", false)]
    [InlineData("/api/v1/fleet/fuel-cards-archive", false)]
    [InlineData("/api/v1/fleet-work/fuel-cards", false)]
    [InlineData("/assets/v1/fleet/fuel-cards", false)]
    public void Reserved_routes_are_sensitive_before_routing(string path, bool sensitive)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        SensitiveHttpRequest.IsMarked(context).ShouldBe(sensitive);
    }
}
