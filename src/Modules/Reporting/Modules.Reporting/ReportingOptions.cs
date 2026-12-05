using Microsoft.Extensions.Options;

namespace GhaylFleet.Modules.Reporting;

public sealed class ReportingOptions
{
    public int MaxExportRows { get; set; } = 2000;
    public int MaxPreviewSize { get; set; } = 100;
    public int MaxScopeMemberships { get; set; } = 20000;
    public int MaxFileBytes { get; set; } = 8 * 1024 * 1024;
    public int MemoryMiB { get; set; } = 1152;
    public int TimeoutSeconds { get; set; } = 60;
    public int MaxConcurrent { get; set; } = 2;
}

public sealed class ReportCapacity(IOptions<ReportingOptions> options) : IDisposable
{
    internal SemaphoreSlim Slots { get; } = new(options.Value.MaxConcurrent);
    public void Dispose() => Slots.Dispose();
}