namespace QuickQR.Core.Payloads;

public sealed class PhoneNormalizationResult
{
    public string Value { get; init; } = string.Empty;
    public bool IsValid { get; init; }
    public bool IsAmbiguous { get; init; }
}
