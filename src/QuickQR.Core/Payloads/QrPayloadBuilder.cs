using System.Text;
using QuickQR.Core.Models;

namespace QuickQR.Core.Payloads;

public sealed class QrPayloadBuilder
{
    public string Build(QrPayloadRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var source = request.SourceText.Trim();
        return request.Type switch
        {
            QrPayloadType.Auto => source,
            QrPayloadType.Text => source,
            QrPayloadType.Phone => BuildPhone(source, request.Fields),
            QrPayloadType.Email => BuildEmail(source, request.Fields),
            QrPayloadType.Url => PayloadSanitizer.NormalizeUrl(source),
            QrPayloadType.Sms => BuildSms(source, request.Fields),
            QrPayloadType.Wifi => BuildWifi(request.Fields),
            QrPayloadType.VCard => BuildVCard(request.Fields),
            QrPayloadType.Address => BuildAddress(source, request.Fields),
            QrPayloadType.Messenger => BuildMessenger(source, request.Fields),
            QrPayloadType.Custom => BuildCustom(source, request.Fields),
            _ => source
        };
    }

    private static string BuildPhone(string source, IReadOnlyDictionary<string, string> fields)
    {
        var phoneSource = GetField(fields, "phone", source);
        var normalized = PayloadSanitizer.NormalizePhone(phoneSource);
        return normalized.IsValid ? "tel:" + normalized.Value : phoneSource.Trim();
    }

    private static string BuildEmail(string source, IReadOnlyDictionary<string, string> fields)
    {
        var email = GetField(fields, "email", source).Trim();
        var subject = GetField(fields, "subject", string.Empty);
        var body = GetField(fields, "body", string.Empty);

        if (string.IsNullOrWhiteSpace(subject) && string.IsNullOrWhiteSpace(body))
        {
            return "mailto:" + email;
        }

        var query = new List<string>();
        if (!string.IsNullOrWhiteSpace(subject))
        {
            query.Add("subject=" + Uri.EscapeDataString(subject));
        }

        if (!string.IsNullOrWhiteSpace(body))
        {
            query.Add("body=" + Uri.EscapeDataString(body));
        }

        return "mailto:" + email + "?" + string.Join("&", query);
    }

    private static string BuildSms(string source, IReadOnlyDictionary<string, string> fields)
    {
        var phoneSource = GetField(fields, "phone", source);
        var normalized = PayloadSanitizer.NormalizePhone(phoneSource);
        var phone = normalized.IsValid ? normalized.Value : phoneSource.Trim();
        var body = GetField(fields, "body", string.Empty);
        var includeBody = bool.TryParse(GetField(fields, "includeBody", "false"), out var enabled) && enabled;

        return !includeBody || string.IsNullOrWhiteSpace(body)
            ? "sms:" + phone
            : "sms:" + phone + "?body=" + Uri.EscapeDataString(body);
    }

    private static string BuildWifi(IReadOnlyDictionary<string, string> fields)
    {
        var ssid = PayloadSanitizer.EscapeWifiValue(GetField(fields, "ssid", string.Empty));
        var password = PayloadSanitizer.EscapeWifiValue(GetField(fields, "password", string.Empty));
        var security = GetField(fields, "security", string.IsNullOrWhiteSpace(password) ? "nopass" : "WPA").Trim();
        var hidden = bool.TryParse(GetField(fields, "hidden", "false"), out var isHidden) && isHidden;

        if (security.Equals("nopass", StringComparison.OrdinalIgnoreCase))
        {
            return hidden
                ? $"WIFI:T:nopass;S:{ssid};H:true;;"
                : $"WIFI:T:nopass;S:{ssid};;";
        }

        return hidden
            ? $"WIFI:T:{security};S:{ssid};P:{password};H:true;;"
            : $"WIFI:T:{security};S:{ssid};P:{password};;";
    }

    private static string BuildVCard(IReadOnlyDictionary<string, string> fields)
    {
        var lines = new List<string>
        {
            "BEGIN:VCARD",
            "VERSION:3.0"
        };

        AddVCardLine(lines, "FN", GetField(fields, "name", string.Empty));
        AddVCardLine(lines, "TEL;TYPE=CELL", PayloadSanitizer.NormalizePhone(GetField(fields, "phone", string.Empty)).Value);
        AddVCardLine(lines, "EMAIL", GetField(fields, "email", string.Empty));
        AddVCardLine(lines, "ORG", GetField(fields, "company", string.Empty));
        AddVCardLine(lines, "TITLE", GetField(fields, "title", string.Empty));
        AddVCardLine(lines, "URL", GetField(fields, "url", string.Empty));
        AddVCardLine(lines, "NOTE", GetField(fields, "note", string.Empty));
        lines.Add("END:VCARD");

        return string.Join(Environment.NewLine, lines);
    }

    private static string BuildAddress(string source, IReadOnlyDictionary<string, string> fields)
    {
        var address = GetField(fields, "address", source).Trim();
        var provider = GetField(fields, "provider", "Google Maps");
        var mode = GetField(fields, "mode", "Search");
        var destination = GetField(fields, "destination", address);

        if (provider.Equals("Apple Maps", StringComparison.OrdinalIgnoreCase))
        {
            return "http://maps.apple.com/?q=" + Uri.EscapeDataString(address);
        }

        if (mode.Equals("Directions", StringComparison.OrdinalIgnoreCase))
        {
            return "https://www.google.com/maps/dir/?api=1&destination=" + Uri.EscapeDataString(destination);
        }

        return "https://www.google.com/maps/search/?api=1&query=" + Uri.EscapeDataString(address);
    }

    private static string BuildMessenger(string source, IReadOnlyDictionary<string, string> fields)
    {
        var platform = GetField(fields, "platform", "Telegram");
        var target = GetField(fields, "target", source).Trim().TrimStart('@');
        var text = GetField(fields, "text", string.Empty);

        if (platform.Equals("WhatsApp", StringComparison.OrdinalIgnoreCase))
        {
            var phone = PayloadSanitizer.NormalizePhone(target).Value.TrimStart('+');
            return string.IsNullOrWhiteSpace(text)
                ? "https://wa.me/" + phone
                : "https://wa.me/" + phone + "?text=" + Uri.EscapeDataString(text);
        }

        if (platform.Equals("Custom URL", StringComparison.OrdinalIgnoreCase))
        {
            return GetField(fields, "url", source).Replace("{text}", Uri.EscapeDataString(source), StringComparison.OrdinalIgnoreCase);
        }

        return "https://t.me/" + target;
    }

    private static string BuildCustom(string source, IReadOnlyDictionary<string, string> fields)
    {
        var template = GetField(fields, "template", string.Empty);
        if (string.IsNullOrWhiteSpace(template))
        {
            return source;
        }

        return template.Replace("{text}", Uri.EscapeDataString(source), StringComparison.OrdinalIgnoreCase);
    }

    private static string GetField(IReadOnlyDictionary<string, string> fields, string key, string fallback)
    {
        return fields.TryGetValue(key, out var value) ? value : fallback;
    }

    private static void AddVCardLine(ICollection<string> lines, string key, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            lines.Add(key + ":" + EscapeVCard(value.Trim()));
        }
    }

    private static string EscapeVCard(string value)
    {
        return value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace(";", "\\;", StringComparison.Ordinal)
            .Replace(",", "\\,", StringComparison.Ordinal)
            .Replace(Environment.NewLine, "\\n", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);
    }
}
