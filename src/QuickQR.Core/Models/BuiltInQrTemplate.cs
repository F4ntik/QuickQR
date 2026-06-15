namespace QuickQR.Core.Models;

public sealed class BuiltInQrTemplate
{
    public string Id { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public QrPayloadType Type { get; init; } = QrPayloadType.Custom;
    public string Reliability { get; init; } = string.Empty;
    public string Warning { get; init; } = string.Empty;
    public IReadOnlyList<QrTemplateFieldDefinition> Fields { get; init; } = [];
}
