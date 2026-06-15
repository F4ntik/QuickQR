using QuickQR.Core.Models;

namespace QuickQR.App.Services;

public sealed class SensitiveDataDetector
{
    private static readonly string[] SensitiveMarkers =
    [
        "password",
        "пароль",
        "bearer ",
        "api_key",
        "api-key",
        "token",
        "ssh-rsa",
        "private key"
    ];

    public bool IsSensitive(QrPayloadType type, string sourceText, string payload)
    {
        if (type == QrPayloadType.Wifi)
        {
            return true;
        }

        var combined = (sourceText + Environment.NewLine + payload).ToLowerInvariant();
        return SensitiveMarkers.Any(combined.Contains);
    }
}
