namespace QuickQR.Core.Models;

public sealed class QrTemplate
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string TemplateText { get; set; } = string.Empty;
    public QrPayloadType Type { get; set; } = QrPayloadType.Custom;
    public bool IsFavorite { get; set; }
}
