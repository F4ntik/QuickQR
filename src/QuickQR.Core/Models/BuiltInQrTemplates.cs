namespace QuickQR.Core.Models;

public static class BuiltInQrTemplates
{
    public static IReadOnlyList<BuiltInQrTemplate> All { get; } =
    [
        new()
        {
            Id = "app-link",
            Category = "Приложение",
            Name = "HTTPS App Link",
            Description = "Надежная HTTPS-ссылка с token для Universal/App Links.",
            Type = QrPayloadType.Url,
            Reliability = "Сильный fallback",
            Warning = "Для открытия приложения нужны Universal Links/App Links на стороне домена.",
            Fields =
            [
                Field("domain", "Домен", "example.com", isRequired: true),
                Field("path", "Путь", "open", defaultValue: "open"),
                Field("token", "Token", "ABC123", isRequired: true),
                Field("customScheme", "Custom URI fallback", "myapp://open?token={token}", isAdvanced: true)
            ]
        },
        new()
        {
            Id = "phone",
            Category = "Системные",
            Name = "Телефон",
            Description = "Открывает системный набор номера через tel:.",
            Type = QrPayloadType.Phone,
            Reliability = "Кроссплатформенно",
            Fields = [Field("phone", "Телефон", "+79991234567", isRequired: true)]
        },
        new()
        {
            Id = "sms",
            Category = "Системные",
            Name = "SMS",
            Description = "Кроссплатформенный SMS QR без текста по умолчанию.",
            Type = QrPayloadType.Sms,
            Reliability = "Кроссплатформенно",
            Warning = "Текст SMS в URI поддерживается неодинаково; включайте его только осознанно.",
            Fields =
            [
                Field("phone", "Телефон", "+79991234567", isRequired: true),
                Field("includeBody", "Добавить текст SMS", kind: QrTemplateFieldKind.Boolean, isAdvanced: true),
                Field("body", "Текст SMS", "Hello", kind: QrTemplateFieldKind.Multiline, isAdvanced: true)
            ]
        },
        new()
        {
            Id = "email",
            Category = "Системные",
            Name = "Email",
            Description = "Создает mailto: с темой и текстом письма.",
            Type = QrPayloadType.Email,
            Reliability = "Кроссплатформенно",
            Fields =
            [
                Field("email", "Email", "client@example.com", isRequired: true),
                Field("subject", "Тема", "Device pairing"),
                Field("body", "Текст", "token=ABC123", kind: QrTemplateFieldKind.Multiline)
            ]
        },
        new()
        {
            Id = "maps",
            Category = "Карты",
            Name = "Карты",
            Description = "Google Maps HTTPS по умолчанию, Apple Maps по выбору.",
            Type = QrPayloadType.Address,
            Reliability = "Сильный fallback",
            Fields =
            [
                Choice("provider", "Провайдер", ["Google Maps", "Apple Maps"], "Google Maps"),
                Choice("mode", "Режим", ["Search", "Directions"], "Search"),
                Field("query", "Поиск", "Dam Square, Amsterdam", defaultValue: "Dam Square, Amsterdam"),
                Field("destination", "Пункт назначения", "Dam Square, Amsterdam", defaultValue: "Dam Square, Amsterdam")
            ]
        },
        new()
        {
            Id = "telegram-profile",
            Category = "Мессенджеры",
            Name = "Telegram профиль/канал",
            Description = "Официальная HTTPS-ссылка t.me.",
            Type = QrPayloadType.Messenger,
            Reliability = "Хороший fallback",
            Fields = [Field("target", "Username", "@quickqr", isRequired: true)]
        },
        new()
        {
            Id = "telegram-bot",
            Category = "Мессенджеры",
            Name = "Telegram bot start",
            Description = "Bot deep link с start payload.",
            Type = QrPayloadType.Messenger,
            Reliability = "Хороший fallback",
            Warning = "Payload Telegram bot должен быть коротким и URL-safe.",
            Fields =
            [
                Field("bot", "Bot username", "quickqr_bot", isRequired: true),
                Field("payload", "Start payload", "ORD_123")
            ]
        },
        new()
        {
            Id = "whatsapp",
            Category = "Мессенджеры",
            Name = "WhatsApp",
            Description = "Официальный click-to-chat через wa.me.",
            Type = QrPayloadType.Messenger,
            Reliability = "Хороший fallback",
            Fields =
            [
                Field("phone", "Телефон", "+31612345678", isRequired: true),
                Field("text", "Текст", "PAIRING TOKEN: ABC123", kind: QrTemplateFieldKind.Multiline)
            ]
        },
        new()
        {
            Id = "slack",
            Category = "Работа",
            Name = "Slack redirect",
            Description = "Slack HTTPS app_redirect по ID команды/канала.",
            Type = QrPayloadType.Messenger,
            Reliability = "Хороший fallback",
            Warning = "Slack app_redirect использует IDs, а не отображаемые имена.",
            Fields =
            [
                Field("team", "Team ID", "T123", defaultValue: "T123"),
                Field("channel", "Channel ID", "C456"),
                Field("user", "User ID", "U789", isAdvanced: true),
                Field("app", "App ID", "A123", isAdvanced: true)
            ]
        },
        new()
        {
            Id = "teams",
            Category = "Работа",
            Name = "Microsoft Teams",
            Description = "Teams HTTPS deep link для чата, встречи или готовой ссылки.",
            Type = QrPayloadType.Messenger,
            Reliability = "Хороший fallback",
            Warning = "Сообщение открывается как черновик, автоматической отправки нет.",
            Fields =
            [
                Choice("mode", "Режим", ["Chat", "Meeting", "Link"], "Chat"),
                Field("users", "Users", "user@example.com", defaultValue: "user@example.com"),
                Field("message", "Сообщение", "Hello Teams", kind: QrTemplateFieldKind.Multiline),
                Field("subject", "Тема встречи", "Demo", isAdvanced: true),
                Field("content", "Описание встречи", "QR review", kind: QrTemplateFieldKind.Multiline, isAdvanced: true),
                Field("url", "Готовая Teams ссылка", "https://teams.microsoft.com/l/...", isAdvanced: true)
            ]
        },
        new()
        {
            Id = "cloud-link",
            Category = "Файлы",
            Name = "Cloud share link",
            Description = "Ссылка на OneDrive, Google Drive, Dropbox или другой HTTPS-контент.",
            Type = QrPayloadType.Url,
            Reliability = "Средний fallback",
            Warning = "Opens content safely; native app opening is not guaranteed.",
            Fields = [Field("url", "Share link", "https://drive.google.com/file/d/...", isRequired: true)]
        },
        new()
        {
            Id = "wifi",
            Category = "Локальные",
            Name = "Wi-Fi",
            Description = "Де-факто формат Wi-Fi QR.",
            Type = QrPayloadType.Wifi,
            Reliability = "Широко поддерживается",
            Warning = "Интерпретация зависит от камеры или QR-сканера.",
            Fields =
            [
                Field("ssid", "SSID", "OfficeWiFi", isRequired: true),
                Choice("security", "Защита", ["WPA", "WEP", "nopass"], "WPA"),
                Field("password", "Пароль", "Sup3rSecret!"),
                Field("hidden", "Скрытая сеть", kind: QrTemplateFieldKind.Boolean)
            ]
        },
        new()
        {
            Id = "vcard",
            Category = "Локальные",
            Name = "Контакт vCard",
            Description = "Контакт в формате vCard 3.0.",
            Type = QrPayloadType.VCard,
            Reliability = "Импорт зависит от сканера",
            Warning = "Для максимальной предсказуемости можно публиковать .vcf по HTTPS.",
            Fields =
            [
                Field("name", "Имя", "Ada Lovelace", isRequired: true),
                Field("phone", "Телефон", "+15550100"),
                Field("email", "Email", "ada@example.com"),
                Field("company", "Компания", "Analytical Engines"),
                Field("title", "Должность", "Researcher"),
                Field("url", "URL", "https://example.com"),
                Field("note", "Заметка", "Met at demo", kind: QrTemplateFieldKind.Multiline)
            ]
        },
        new()
        {
            Id = "calendar",
            Category = "Локальные",
            Name = "Событие Calendar",
            Description = "VEVENT в iCalendar.",
            Type = QrPayloadType.Custom,
            Reliability = "Импорт зависит от сканера",
            Warning = "Поддержка зависит от камеры или QR-сканера; HTTPS на .ics надежнее.",
            Fields =
            [
                Field("summary", "Название", "Demo", isRequired: true),
                Field("startsAt", "Начало", "20260615T090000Z", isRequired: true),
                Field("endsAt", "Окончание", "20260615T100000Z", isRequired: true),
                Field("location", "Место", "Amsterdam"),
                Field("description", "Описание", "QR review", kind: QrTemplateFieldKind.Multiline)
            ]
        }
    ];

    public static BuiltInQrTemplate? Find(string id)
    {
        return All.FirstOrDefault(template => template.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
    }

    private static QrTemplateFieldDefinition Field(
        string key,
        string label,
        string placeholder = "",
        QrTemplateFieldKind kind = QrTemplateFieldKind.Text,
        string defaultValue = "",
        bool isRequired = false,
        bool isAdvanced = false)
    {
        if (isRequired && string.IsNullOrWhiteSpace(defaultValue))
        {
            defaultValue = placeholder;
        }

        return new QrTemplateFieldDefinition
        {
            Key = key,
            Label = label,
            Placeholder = placeholder,
            Kind = kind,
            DefaultValue = defaultValue,
            IsRequired = isRequired,
            IsAdvanced = isAdvanced
        };
    }

    private static QrTemplateFieldDefinition Choice(
        string key,
        string label,
        IReadOnlyList<string> options,
        string defaultValue)
    {
        return new QrTemplateFieldDefinition
        {
            Key = key,
            Label = label,
            Kind = QrTemplateFieldKind.Choice,
            DefaultValue = defaultValue,
            Options = options,
            IsRequired = true
        };
    }
}
