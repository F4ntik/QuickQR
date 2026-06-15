using QuickQR.Core.Models;

namespace QuickQR.Core.Payloads;

public sealed class QrPayloadRequest
{
    public QrPayloadType Type { get; init; }
    public string SourceText { get; init; } = string.Empty;
    public Dictionary<string, string> Fields { get; init; } = new(StringComparer.OrdinalIgnoreCase);
}
