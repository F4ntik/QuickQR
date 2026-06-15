using System.Text.RegularExpressions;
using QuickQR.Core.Models;
using QuickQR.Core.Payloads;

namespace QuickQR.Core.Detection;

public sealed partial class QrTypeDetector
{
    public DetectionResult Detect(string? input, QrPayloadType defaultTypeWhenUnsure = QrPayloadType.Text)
    {
        var value = input?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(value))
        {
            return new DetectionResult
            {
                Type = defaultTypeWhenUnsure,
                Confidence = 0,
                Reason = "Пустой текст",
                IsAmbiguous = true
            };
        }

        if (EmailRegex().IsMatch(value))
        {
            return new DetectionResult
            {
                Type = QrPayloadType.Email,
                Confidence = 0.98,
                Reason = "Похоже на email",
                IsAmbiguous = false
            };
        }

        var phone = PayloadSanitizer.NormalizePhone(value);
        if (phone.IsValid)
        {
            return new DetectionResult
            {
                Type = QrPayloadType.Phone,
                Confidence = 0.95,
                Reason = "Похоже на номер телефона",
                IsAmbiguous = false
            };
        }

        if (phone.IsAmbiguous)
        {
            return new DetectionResult
            {
                Type = defaultTypeWhenUnsure,
                Confidence = 0.35,
                Reason = "Похоже на короткий или сомнительный номер",
                IsAmbiguous = true
            };
        }

        if (LooksLikeUrl(value))
        {
            return new DetectionResult
            {
                Type = QrPayloadType.Url,
                Confidence = 0.9,
                Reason = "Похоже на ссылку",
                IsAmbiguous = false
            };
        }

        return new DetectionResult
        {
            Type = defaultTypeWhenUnsure,
            Confidence = 0.5,
            Reason = "Используется тип по умолчанию",
            IsAmbiguous = defaultTypeWhenUnsure != QrPayloadType.Text
        };
    }

    private static bool LooksLikeUrl(string value)
    {
        if (value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (value.Contains(' ') || value.Contains('@'))
        {
            return false;
        }

        return DomainRegex().IsMatch(value);
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"^(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,}(?::\d{1,5})?(?:[/?#][^\s]*)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DomainRegex();
}
