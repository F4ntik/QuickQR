using QuickQR.Core.Models;

namespace QuickQR.Core.Payloads;

public sealed class QrTemplateBuildResult
{
    public required BuiltInQrTemplate Template { get; init; }
    public required string Payload { get; init; }
    public required QrPayloadType Type { get; init; }
    public string Warning { get; init; } = string.Empty;
}
