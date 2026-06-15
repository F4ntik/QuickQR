using System.Globalization;
using QuickQR.Core.Models;

namespace QuickQR.Core.Payloads;

public sealed class QrTemplatePayloadBuilder
{
    private readonly QrPayloadBuilder _payloadBuilder = new();

    public QrTemplateBuildResult Build(QrTemplateBuildRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var template = BuiltInQrTemplates.Find(request.TemplateId)
            ?? throw new ArgumentException("Unknown QR template: " + request.TemplateId, nameof(request));
        var payload = template.Id switch
        {
            "app-link" => BuildAppLink(request.Fields),
            "phone" => _payloadBuilder.Build(Request(QrPayloadType.Phone, request.Fields, Field(request.Fields, "phone"))),
            "sms" => _payloadBuilder.Build(Request(QrPayloadType.Sms, request.Fields, Field(request.Fields, "phone"))),
            "email" => _payloadBuilder.Build(Request(QrPayloadType.Email, request.Fields, Field(request.Fields, "email"))),
            "maps" => BuildMaps(request.Fields),
            "telegram-profile" => BuildTelegramProfile(request.Fields),
            "telegram-bot" => BuildTelegramBot(request.Fields),
            "whatsapp" => BuildWhatsApp(request.Fields),
            "slack" => BuildSlack(request.Fields),
            "teams" => BuildTeams(request.Fields),
            "cloud-link" => PayloadSanitizer.NormalizeUrl(Field(request.Fields, "url")),
            "wifi" => _payloadBuilder.Build(Request(QrPayloadType.Wifi, request.Fields)),
            "vcard" => _payloadBuilder.Build(Request(QrPayloadType.VCard, request.Fields)),
            "calendar" => BuildCalendar(request.Fields),
            _ => throw new ArgumentException("Unsupported QR template: " + template.Id, nameof(request))
        };

        return new QrTemplateBuildResult
        {
            Template = template,
            Type = template.Type,
            Payload = payload,
            Warning = template.Warning
        };
    }

    private static QrPayloadRequest Request(
        QrPayloadType type,
        Dictionary<string, string> fields,
        string sourceText = "")
    {
        return new QrPayloadRequest
        {
            Type = type,
            SourceText = sourceText,
            Fields = new Dictionary<string, string>(fields, StringComparer.OrdinalIgnoreCase)
        };
    }

    private static string BuildAppLink(IReadOnlyDictionary<string, string> fields)
    {
        var domain = Field(fields, "domain").Trim();
        var path = Field(fields, "path", "open").Trim().Trim('/');
        var token = Field(fields, "token").Trim();
        var baseUrl = PayloadSanitizer.NormalizeUrl(string.IsNullOrWhiteSpace(path) ? domain : domain + "/" + path);

        return AppendQuery(baseUrl, [("token", token)]);
    }

    private static string BuildMaps(IReadOnlyDictionary<string, string> fields)
    {
        var provider = Field(fields, "provider", "Google Maps");
        var mode = Field(fields, "mode", "Search");
        var query = Field(fields, "query");
        var destination = Field(fields, "destination", query);

        if (provider.Equals("Apple Maps", StringComparison.OrdinalIgnoreCase))
        {
            return AppendQuery("http://maps.apple.com/", [("q", string.IsNullOrWhiteSpace(query) ? destination : query)]);
        }

        if (mode.Equals("Directions", StringComparison.OrdinalIgnoreCase))
        {
            return AppendQuery("https://www.google.com/maps/dir/", [("api", "1"), ("destination", destination)]);
        }

        return AppendQuery("https://www.google.com/maps/search/", [("api", "1"), ("query", query)]);
    }

    private static string BuildTelegramProfile(IReadOnlyDictionary<string, string> fields)
    {
        var target = Field(fields, "target").Trim().TrimStart('@');
        return "https://t.me/" + Uri.EscapeDataString(target);
    }

    private static string BuildTelegramBot(IReadOnlyDictionary<string, string> fields)
    {
        var bot = Field(fields, "bot").Trim().TrimStart('@');
        var payload = Field(fields, "payload").Trim();
        var url = "https://t.me/" + Uri.EscapeDataString(bot);
        return string.IsNullOrWhiteSpace(payload)
            ? url
            : AppendQuery(url, [("start", payload)]);
    }

    private static string BuildWhatsApp(IReadOnlyDictionary<string, string> fields)
    {
        var phone = PayloadSanitizer.NormalizePhone(Field(fields, "phone")).Value.TrimStart('+');
        var text = Field(fields, "text");
        var url = "https://wa.me/" + phone;

        return string.IsNullOrWhiteSpace(text)
            ? url
            : AppendQuery(url, [("text", text)]);
    }

    private static string BuildSlack(IReadOnlyDictionary<string, string> fields)
    {
        return AppendQuery("https://slack.com/app_redirect",
        [
            ("team", Field(fields, "team")),
            ("channel", Field(fields, "channel")),
            ("user", Field(fields, "user")),
            ("app", Field(fields, "app"))
        ]);
    }

    private static string BuildTeams(IReadOnlyDictionary<string, string> fields)
    {
        var mode = Field(fields, "mode", "Chat");
        if (mode.Equals("Meeting", StringComparison.OrdinalIgnoreCase))
        {
            return AppendQuery("https://teams.microsoft.com/l/meeting/new",
            [
                ("subject", Field(fields, "subject")),
                ("content", Field(fields, "content"))
            ]);
        }

        if (mode.Equals("Link", StringComparison.OrdinalIgnoreCase))
        {
            return PayloadSanitizer.NormalizeUrl(Field(fields, "url"));
        }

        return AppendQuery("https://teams.microsoft.com/l/chat/0/0",
        [
            ("users", Field(fields, "users")),
            ("message", Field(fields, "message"))
        ]);
    }

    private static string BuildCalendar(IReadOnlyDictionary<string, string> fields)
    {
        var lines = new List<string>
        {
            "BEGIN:VCALENDAR",
            "VERSION:2.0",
            "PRODID:-//QuickQR//Template Constructors//EN",
            "BEGIN:VEVENT"
        };

        AddCalendarLine(lines, "SUMMARY", Field(fields, "summary"));
        AddCalendarLine(lines, "DTSTART", NormalizeCalendarDate(Field(fields, "startsAt")));
        AddCalendarLine(lines, "DTEND", NormalizeCalendarDate(Field(fields, "endsAt")));
        AddCalendarLine(lines, "LOCATION", Field(fields, "location"));
        AddCalendarLine(lines, "DESCRIPTION", Field(fields, "description"));
        lines.Add("END:VEVENT");
        lines.Add("END:VCALENDAR");

        return string.Join(Environment.NewLine, lines);
    }

    private static string NormalizeCalendarDate(string value)
    {
        var trimmed = value.Trim();
        if (DateTimeOffset.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
        {
            return parsed.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        }

        return trimmed
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace(":", string.Empty, StringComparison.Ordinal)
            .Replace(" ", "T", StringComparison.Ordinal);
    }

    private static void AddCalendarLine(ICollection<string> lines, string key, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            lines.Add(key + ":" + EscapeCalendarValue(value.Trim()));
        }
    }

    private static string EscapeCalendarValue(string value)
    {
        return value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace(";", "\\;", StringComparison.Ordinal)
            .Replace(",", "\\,", StringComparison.Ordinal)
            .Replace("\r\n", "\\n", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);
    }

    private static string AppendQuery(string url, IReadOnlyList<(string Key, string Value)> values)
    {
        var query = values
            .Where(pair => !string.IsNullOrWhiteSpace(pair.Value))
            .Select(pair => Uri.EscapeDataString(pair.Key) + "=" + Uri.EscapeDataString(pair.Value.Trim()))
            .ToList();

        if (query.Count == 0)
        {
            return url;
        }

        return url + (url.Contains('?', StringComparison.Ordinal) ? "&" : "?") + string.Join("&", query);
    }

    private static string Field(IReadOnlyDictionary<string, string> fields, string key, string fallback = "")
    {
        return fields.TryGetValue(key, out var value) ? value : fallback;
    }
}
