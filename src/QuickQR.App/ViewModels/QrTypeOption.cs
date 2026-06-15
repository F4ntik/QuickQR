using QuickQR.Core.Models;

namespace QuickQR.App.ViewModels;

public sealed class QrTypeOption
{
    public QrTypeOption(QrPayloadType type, string displayName)
    {
        Type = type;
        DisplayName = displayName;
    }

    public QrPayloadType Type { get; }
    public string DisplayName { get; }
}
