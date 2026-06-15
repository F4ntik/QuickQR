using System.Text;
using System.Text.RegularExpressions;

namespace QuickQR.Core.Payloads;

public static partial class PayloadSanitizer
{
    public static PhoneNormalizationResult NormalizePhone(string? source)
    {
        var value = source?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(value))
        {
            return new PhoneNormalizationResult();
        }

        var cleaned = PhoneCleanupRegex().Replace(value, string.Empty);
        if (!PhoneCandidateRegex().IsMatch(cleaned))
        {
            return new PhoneNormalizationResult { Value = cleaned };
        }

        var digits = cleaned.StartsWith('+') ? cleaned[1..] : cleaned;
        var normalized = cleaned;

        if (digits.Length == 11 && digits.StartsWith('8'))
        {
            normalized = "+7" + digits[1..];
        }
        else if (digits.Length == 11 && digits.StartsWith('7'))
        {
            normalized = "+" + digits;
        }
        else if (cleaned.StartsWith('+') && digits.Length is >= 10 and <= 15)
        {
            normalized = cleaned;
        }
        else if (!cleaned.StartsWith('+') && digits.Length is >= 10 and <= 15)
        {
            normalized = "+" + digits;
        }

        var isValid = normalized.StartsWith('+') && normalized[1..].Length is >= 10 and <= 15 && normalized[1..].All(char.IsDigit);
        var isAmbiguous = !isValid && digits.Length is >= 7 and < 10 && digits.All(char.IsDigit);

        return new PhoneNormalizationResult
        {
            Value = normalized,
            IsValid = isValid,
            IsAmbiguous = isAmbiguous
        };
    }

    public static string NormalizeUrl(string? source)
    {
        var value = source?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        if (value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return value;
        }

        return "https://" + value;
    }

    public static string EscapeWifiValue(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            if (character is '\\' or ';' or ',' or ':' or '"')
            {
                builder.Append('\\');
            }

            builder.Append(character);
        }

        return builder.ToString();
    }

    [GeneratedRegex(@"[\s\-\(\)]", RegexOptions.CultureInvariant)]
    private static partial Regex PhoneCleanupRegex();

    [GeneratedRegex(@"^\+?\d+$", RegexOptions.CultureInvariant)]
    private static partial Regex PhoneCandidateRegex();
}
