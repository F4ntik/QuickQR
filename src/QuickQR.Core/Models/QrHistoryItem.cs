namespace QuickQR.Core.Models;

public sealed class QrHistoryItem
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public DateTime CreatedAt { get; init; } = DateTime.Now;
    public QrPayloadType Type { get; init; }
    public string DisplayName { get; init; } = string.Empty;
    public string SourceText { get; init; } = string.Empty;
    public string Payload { get; init; } = string.Empty;
    public bool IsFavorite { get; set; }
    public bool IsSensitive { get; init; }
}
