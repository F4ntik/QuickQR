namespace QuickQR.Core.Payloads;

public sealed class QrTemplateBuildRequest
{
    public string TemplateId { get; init; } = string.Empty;
    public Dictionary<string, string> Fields { get; init; } = new(StringComparer.OrdinalIgnoreCase);
}
