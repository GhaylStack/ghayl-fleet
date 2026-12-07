using System.Net;
using System.Text;
using GhaylFleet.Framework.Core.Exceptions;
using GhaylFleet.Modules.Fleet.Domain;
using GhaylFleet.Modules.Fleet.Services;
using Microsoft.AspNetCore.Http;
using Shouldly;
using Xunit;

namespace Fleet.Tests;

public sealed class FleetFuelCardRequestTests
{
    private const string Body = """[{"provider":"DEMO","transactionId":"Ref-001","vehicleCode":"CAR-01","occurredAt":"2026-12-05T10:00:00Z","amount":"3.250","currency":"OMR","litres":"12.345","odometerKm":null}]""";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static HttpRequest Request(Stream body, long? length = null, string? mediaType = "application/json")
    {
        var request = new DefaultHttpContext().Request;
        request.ContentType = mediaType;
        request.ContentLength = length;
        request.Body = body;
        return request;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("application/json")]
    [InlineData("application/json; charset=utf-8")]
    [InlineData("APPLICATION/JSON; charset=UTF-8")]
    public async Task Explicit_json_and_bounded_chunked_body_are_supported(string? mediaType)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(Body);
        await using var stream = new ChunkedStream(bytes);
        var request = Request(stream, mediaType: mediaType);
        if (mediaType is null)
        {
            await RejectAsync(request);
            stream.BytesRead.ShouldBe(0);
            return;
        }

        var rows = await FleetFuelCardRequest.ReadAsync(request, Ct);
        rows.Single()!.Amount.ShouldBe("3.250");
        stream.BytesRead.ShouldBe(bytes.Length);
    }

    [Theory]
    [InlineData("text/plain")]
    [InlineData("application/json; charset=utf-16")]
    [InlineData("application/json, text/plain")]
    public async Task Unsupported_content_type_is_rejected_before_reading(string mediaType)
    {
        await using var stream = new ChunkedStream(Encoding.UTF8.GetBytes(Body));
        await RejectAsync(Request(stream, mediaType: mediaType));
        stream.BytesRead.ShouldBe(0);
    }

    [Theory]
    [InlineData("gzip")]
    [InlineData("br")]
    [InlineData("identity")]
    public async Task Encoded_requests_are_rejected_before_reading(string encoding)
    {
        await using var stream = new ChunkedStream(Encoding.UTF8.GetBytes(Body));
        var request = Request(stream);
        request.Headers.ContentEncoding = encoding;
        await RejectAsync(request);
        stream.BytesRead.ShouldBe(0);
    }

    [Fact]
    public async Task Oversized_declared_length_is_rejected_without_reading()
    {
        await using var stream = new ChunkedStream(Encoding.UTF8.GetBytes(Body));
        await RejectAsync(Request(stream, FleetFuelCardJson.MaximumBytes + 1L));
        stream.BytesRead.ShouldBe(0);
    }

    [Fact]
    public async Task Unknown_length_oversize_stops_at_one_extra_byte()
    {
        await using var stream = new ChunkedStream(new byte[FleetFuelCardJson.MaximumBytes + 4096]);
        await RejectAsync(Request(stream));
        stream.BytesRead.ShouldBe(FleetFuelCardJson.MaximumBytes + 1);
    }

    [Fact]
    public async Task Exact_limit_with_valid_json_and_trailing_whitespace_is_accepted()
    {
        byte[] bytes = new byte[FleetFuelCardJson.MaximumBytes];
        Array.Fill(bytes, (byte)' ');
        Encoding.UTF8.GetBytes(Body).CopyTo(bytes, 0);
        await using var stream = new ChunkedStream(bytes);
        (await FleetFuelCardRequest.ReadAsync(Request(stream, bytes.Length), Ct)).Count.ShouldBe(1);
        stream.BytesRead.ShouldBe(bytes.Length);
    }

    [Fact]
    public async Task Empty_and_mismatched_declared_lengths_are_rejected()
    {
        await using var empty = new ChunkedStream([]);
        await RejectAsync(Request(empty));
        byte[] bytes = Encoding.UTF8.GetBytes(Body);
        await using var shortStream = new ChunkedStream(bytes);
        await RejectAsync(Request(shortStream, bytes.Length + 1));
        await using var longStream = new ChunkedStream(bytes);
        await RejectAsync(Request(longStream, bytes.Length - 1));
    }

    [Fact]
    public async Task Transport_errors_are_sanitized_without_retaining_the_original_exception()
    {
        await using var stream = new ChunkedStream([], fail: true);
        var error = await Should.ThrowAsync<CustomException>(() =>
            FleetFuelCardRequest.ReadAsync(Request(stream), Ct));
        error.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        error.MessageKey.ShouldBe("Fleet.FuelCardPayloadInvalid");
        error.InnerException.ShouldBeNull();
        error.ToString().ShouldNotContain("SYNTHETIC-SECRET");
    }

    [Fact]
    public async Task Cancellation_does_not_read_the_body()
    {
        await using var stream = new ChunkedStream(Encoding.UTF8.GetBytes(Body));
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(() =>
            FleetFuelCardRequest.ReadAsync(Request(stream), cancellation.Token));
        stream.BytesRead.ShouldBe(0);
    }

    private static async Task RejectAsync(HttpRequest request)
    {
        var error = await Should.ThrowAsync<CustomException>(() => FleetFuelCardRequest.ReadAsync(request, Ct));
        error.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        error.MessageKey.ShouldBe("Fleet.FuelCardPayloadInvalid");
    }

    // Model the forward-only request-body contract and short asynchronous reads,
    // not Kestrel or a real proxy. No synchronous reads are used by the boundary.
    private sealed class ChunkedStream(byte[] bytes, bool fail = false) : Stream
    {
        public int BytesRead { get; private set; }
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (fail) throw new IOException("SYNTHETIC-SECRET");
            int count = Math.Min(Math.Min(buffer.Length, 4096), bytes.Length - BytesRead);
            bytes.AsMemory(BytesRead, count).CopyTo(buffer);
            BytesRead += count;
            return ValueTask.FromResult(count);
        }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
