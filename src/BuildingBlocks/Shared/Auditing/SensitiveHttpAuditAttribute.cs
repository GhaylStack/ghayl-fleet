namespace GhaylFleet.Framework.Shared.Auditing;

/// <summary>
/// Opt-in endpoint metadata for sensitive HTTP payloads. The HTTP audit
/// middleware records only activity metadata or a redacted exception event,
/// without reading or replacing either body. This does not by itself configure
/// other logging, diagnostics, exception handlers, proxies or telemetry.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
public sealed class SensitiveHttpAuditAttribute : Attribute { }
