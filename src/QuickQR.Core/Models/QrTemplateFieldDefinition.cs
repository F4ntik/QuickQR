namespace QuickQR.Core.Models;

public sealed class QrTemplateFieldDefinition
{
    public string Key { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
    public string Placeholder { get; init; } = string.Empty;
    public QrTemplateFieldKind Kind { get; init; } = QrTemplateFieldKind.Text;
    public string DefaultValue { get; init; } = string.Empty;
    public bool IsRequired { get; init; }
    public bool IsAdvanced { get; init; }
    public IReadOnlyList<string> Options { get; init; } = [];
}
