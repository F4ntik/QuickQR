using QuickQR.Core.Models;

namespace QuickQR.Core.Detection;

public sealed class DetectionResult
{
    public QrPayloadType Type { get; init; }
    public double Confidence { get; init; }
    public string Reason { get; init; } = string.Empty;
    public bool IsAmbiguous { get; init; }
}
