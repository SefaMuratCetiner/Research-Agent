using ResearchAgent.Web;

namespace Telemetry.EntryPoints.Common;

/// <summary>The OTLP/HTTP JSON receiver paths.</summary>
public sealed class OtlpGroup : IEndpointGroup
{
    public string Prefix => "/v1";
}
