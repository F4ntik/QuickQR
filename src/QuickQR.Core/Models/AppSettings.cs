namespace QuickQR.Core.Models;

public sealed class AppSettings
{
    public string Hotkey { get; set; } = "Ctrl+Shift+Q";
    public bool StartWithWindows { get; set; }
    public bool AlwaysOnTop { get; set; } = true;
    public bool RestoreClipboardAfterCapture { get; set; } = true;
    public bool SaveHistory { get; set; } = true;
    public int MaxHistoryItems { get; set; } = 500;
    public bool DoNotSaveSensitiveData { get; set; } = true;
    public bool DoNotSaveWifiPasswords { get; set; } = true;
    public string Theme { get; set; } = "System";
    public string Language { get; set; } = "ru-RU";
    public string ErrorCorrectionLevel { get; set; } = "M";
    public int QrZoomSize { get; set; } = 560;
    public QrPayloadType DefaultTypeWhenUnsure { get; set; } = QrPayloadType.Text;
}
