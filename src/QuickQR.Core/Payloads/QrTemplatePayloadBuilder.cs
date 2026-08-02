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
        var validationErrors = Validate(request);
        if (validationErrors.Count > 0)
        {
            throw new QrTemplateValidationException(validationErrors);
        }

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

    public IReadOnlyList<QrTemplateValidationError> Validate(QrTemplateBuildRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var template = BuiltInQrTemplates.Find(request.TemplateId);
        if (template is null)
        {
            return [new("template", "Неизвестный QR-шаблон.")];
        }

        var errors = new List<QrTemplateValidationError>();
        foreach (var field in template.Fields.Where(field => field.IsRequired))
        {
            if ((!request.Fields.TryGetValue(field.Key, out var value) || string.IsNullOrWhiteSpace(value)) &&
                string.IsNullOrWhiteSpace(field.DefaultValue))
            {
                errors.Add(new QrTemplateValidationError(field.Key, $"Заполните поле «{field.Label}»."));
            }
        }

        foreach (var field in template.Fields.Where(field => field.Kind == QrTemplateFieldKind.Choice))
        {
            var value = Field(request.Fields, field.Key, field.DefaultValue);
            if (!field.Options.Contains(value, StringComparer.OrdinalIgnoreCase))
            {
                errors.Add(new QrTemplateValidationError(field.Key, "Выберите допустимое значение."));
            }
        }

        switch (template.Id)
        {
            case "app-link":
                RequireHttpUrl(errors, request.Fields, "domain", "Укажите корректный HTTP/HTTPS домен.");
                RequireAbsoluteUriWhenProvided(errors, request.Fields, "customScheme", "Укажите корректный custom URI.");
                break;
            case "phone":
            case "sms":
            case "whatsapp":
                RequireInternationalPhone(errors, request.Fields, "phone");
                break;
            case "email":
                RequireEmail(errors, request.Fields, "email");
                break;
            case "maps":
                var mode = Field(request.Fields, "mode", "Search");
                RequireValue(errors, request.Fields, mode.Equals("Directions", StringComparison.OrdinalIgnoreCase) ? "destination" : "query");
                break;
            case "telegram-profile":
                RequireValueAfterAt(errors, request.Fields, "target");
                break;
            case "telegram-bot":
                RequireValueAfterAt(errors, request.Fields, "bot");
                break;
            case "cloud-link":
                RequireHttpUrl(errors, request.Fields, "url", "Укажите абсолютную HTTP/HTTPS ссылку.");
                break;
            case "wifi":
                RequireValue(errors, request.Fields, "ssid");
                var security = Field(request.Fields, "security", "WPA");
                if (!new[] { "WPA", "WEP", "nopass" }.Contains(security, StringComparer.OrdinalIgnoreCase))
                {
                    errors.Add(new QrTemplateValidationError("security", "Выберите WPA, WEP или nopass."));
                }
                break;
            case "vcard":
                RequireValue(errors, request.Fields, "name");
                break;
            case "calendar":
                RequireValue(errors, request.Fields, "summary");
                ValidateCalendarDates(errors, request.Fields);
                break;
            case "slack":
                if (new[] { "team", "channel", "user", "app" }.All(key => string.IsNullOrWhiteSpace(Field(request.Fields, key))))
                {
                    errors.Add(new QrTemplateValidationError("team", "Укажите хотя бы один Slack ID."));
                }
                break;
            case "teams":
                ValidateTeams(errors, request.Fields);
                break;
        }

        return errors;
    }

    private static void RequireValue(
        ICollection<QrTemplateValidationError> errors,
        IReadOnlyDictionary<string, string> fields,
        string key)
    {
        if (string.IsNullOrWhiteSpace(Field(fields, key)))
        {
            errors.Add(new QrTemplateValidationError(key, "Заполните обязательное поле."));
        }
    }

    private static void RequireValueAfterAt(
        ICollection<QrTemplateValidationError> errors,
        IReadOnlyDictionary<string, string> fields,
        string key)
    {
        if (string.IsNullOrWhiteSpace(Field(fields, key).Trim().TrimStart('@')))
        {
            errors.Add(new QrTemplateValidationError(key, "Укажите username."));
        }
    }

    private static void RequireInternationalPhone(
        ICollection<QrTemplateValidationError> errors,
        IReadOnlyDictionary<string, string> fields,
        string key)
    {
        if (!PayloadSanitizer.NormalizePhone(Field(fields, key)).IsValid)
        {
            errors.Add(new QrTemplateValidationError(key, "Укажите международный номер или поддерживаемый российский формат."));
        }
    }

    private static void RequireEmail(
        ICollection<QrTemplateValidationError> errors,
        IReadOnlyDictionary<string, string> fields,
        string key)
    {
        var value = Field(fields, key).Trim();
        if (string.IsNullOrWhiteSpace(value) || value.Count(character => character == '@') != 1 ||
            value.StartsWith('@') || value.EndsWith('@') || !value[(value.IndexOf('@') + 1)..].Contains('.'))
        {
            errors.Add(new QrTemplateValidationError(key, "Укажите корректный email."));
        }
    }

    private static void RequireHttpUrl(
        ICollection<QrTemplateValidationError> errors,
        IReadOnlyDictionary<string, string> fields,
        string key,
        string message)
    {
        var value = Field(fields, key).Trim();
        if (!Uri.TryCreate(value.Contains("://", StringComparison.Ordinal) ? value : "https://" + value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) || string.IsNullOrWhiteSpace(uri.Host))
        {
            errors.Add(new QrTemplateValidationError(key, message));
        }
    }

    private static void RequireAbsoluteUriWhenProvided(
        ICollection<QrTemplateValidationError> errors,
        IReadOnlyDictionary<string, string> fields,
        string key,
        string message)
    {
        var value = Field(fields, key).Trim();
        if (!string.IsNullOrWhiteSpace(value) &&
            (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || string.IsNullOrWhiteSpace(uri.Scheme)))
        {
            errors.Add(new QrTemplateValidationError(key, message));
        }
    }

    private static void ValidateCalendarDates(
        ICollection<QrTemplateValidationError> errors,
        IReadOnlyDictionary<string, string> fields)
    {
        var startsAt = Field(fields, "startsAt");
        var endsAt = Field(fields, "endsAt");
        if (!TryParseCalendarDate(startsAt, out var start))
        {
            errors.Add(new QrTemplateValidationError("startsAt", "Укажите корректное время начала."));
        }

        if (!TryParseCalendarDate(endsAt, out var end))
        {
            errors.Add(new QrTemplateValidationError("endsAt", "Укажите корректное время окончания."));
        }
        else if (TryParseCalendarDate(startsAt, out start) && end <= start)
        {
            errors.Add(new QrTemplateValidationError("endsAt", "Время окончания должно быть позже начала."));
        }
    }

    private static bool TryParseCalendarDate(string value, out DateTimeOffset result)
    {
        return DateTimeOffset.TryParseExact(
                   value.Trim(),
                   ["yyyyMMdd'T'HHmmss'Z'", "yyyyMMdd'T'HHmmssK"],
                   CultureInfo.InvariantCulture,
                   DateTimeStyles.AssumeUniversal,
                   out result) ||
               DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out result);
    }

    private static void ValidateTeams(
        ICollection<QrTemplateValidationError> errors,
        IReadOnlyDictionary<string, string> fields)
    {
        var mode = Field(fields, "mode", "Chat");
        if (mode.Equals("Link", StringComparison.OrdinalIgnoreCase))
        {
            RequireHttpUrl(errors, fields, "url", "Укажите абсолютную Teams ссылку.");
        }
        else if (mode.Equals("Meeting", StringComparison.OrdinalIgnoreCase))
        {
            RequireValue(errors, fields, "subject");
        }
        else
        {
            RequireValue(errors, fields, "users");
        }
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
        var customScheme = Field(fields, "customScheme").Trim();
        if (!string.IsNullOrWhiteSpace(customScheme))
        {
            return customScheme.Replace("{token}", Uri.EscapeDataString(token), StringComparison.Ordinal);
        }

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
