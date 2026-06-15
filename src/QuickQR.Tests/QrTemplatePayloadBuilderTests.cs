using QuickQR.Core.Models;
using QuickQR.Core.Payloads;

namespace QuickQR.Tests;

public sealed class QrTemplatePayloadBuilderTests
{
    private readonly QrTemplatePayloadBuilder _builder = new();

    [Fact]
    public void Catalog_contains_practical_research_template_set()
    {
        var ids = BuiltInQrTemplates.All.Select(template => template.Id).ToHashSet(StringComparer.Ordinal);

        Assert.Contains("app-link", ids);
        Assert.Contains("phone", ids);
        Assert.Contains("sms", ids);
        Assert.Contains("email", ids);
        Assert.Contains("maps", ids);
        Assert.Contains("telegram-profile", ids);
        Assert.Contains("telegram-bot", ids);
        Assert.Contains("whatsapp", ids);
        Assert.Contains("slack", ids);
        Assert.Contains("teams", ids);
        Assert.Contains("cloud-link", ids);
        Assert.Contains("wifi", ids);
        Assert.Contains("vcard", ids);
        Assert.Contains("calendar", ids);
    }

    [Fact]
    public void Build_creates_https_app_link_with_encoded_token()
    {
        var result = Build("app-link", new()
        {
            ["domain"] = "example.com",
            ["path"] = "open",
            ["token"] = "ABC 123"
        });

        Assert.Equal(QrPayloadType.Url, result.Type);
        Assert.Equal("https://example.com/open?token=ABC%20123", result.Payload);
    }

    [Fact]
    public void Build_creates_phone_link()
    {
        var result = Build("phone", new()
        {
            ["phone"] = "+7 999 123-45-67"
        });

        Assert.Equal(QrPayloadType.Phone, result.Type);
        Assert.Equal("tel:+79991234567", result.Payload);
    }

    [Fact]
    public void Build_creates_cross_platform_sms_without_body_by_default()
    {
        var result = Build("sms", new()
        {
            ["phone"] = "+7 999 123-45-67",
            ["body"] = "Hello"
        });

        Assert.Equal(QrPayloadType.Sms, result.Type);
        Assert.Equal("sms:+79991234567", result.Payload);
    }

    [Fact]
    public void Build_creates_sms_body_only_when_explicitly_enabled()
    {
        var result = Build("sms", new()
        {
            ["phone"] = "+7 999 123-45-67",
            ["includeBody"] = "true",
            ["body"] = "Hello world"
        });

        Assert.Equal("sms:+79991234567?body=Hello%20world", result.Payload);
    }

    [Fact]
    public void Build_creates_mailto_with_encoded_subject_and_body()
    {
        var result = Build("email", new()
        {
            ["email"] = "client@example.com",
            ["subject"] = "Device pairing",
            ["body"] = "token=ABC 123"
        });

        Assert.Equal(QrPayloadType.Email, result.Type);
        Assert.Equal("mailto:client@example.com?subject=Device%20pairing&body=token%3DABC%20123", result.Payload);
    }

    [Fact]
    public void Build_creates_google_maps_search_url()
    {
        var result = Build("maps", new()
        {
            ["provider"] = "Google Maps",
            ["mode"] = "Search",
            ["query"] = "Dam Square, Amsterdam"
        });

        Assert.Equal(QrPayloadType.Address, result.Type);
        Assert.Equal("https://www.google.com/maps/search/?api=1&query=Dam%20Square%2C%20Amsterdam", result.Payload);
    }

    [Fact]
    public void Build_creates_google_maps_directions_url()
    {
        var result = Build("maps", new()
        {
            ["provider"] = "Google Maps",
            ["mode"] = "Directions",
            ["destination"] = "Dam Square, Amsterdam"
        });

        Assert.Equal("https://www.google.com/maps/dir/?api=1&destination=Dam%20Square%2C%20Amsterdam", result.Payload);
    }

    [Fact]
    public void Build_creates_apple_maps_url_when_selected()
    {
        var result = Build("maps", new()
        {
            ["provider"] = "Apple Maps",
            ["query"] = "Amsterdam"
        });

        Assert.Equal("http://maps.apple.com/?q=Amsterdam", result.Payload);
    }

    [Fact]
    public void Build_creates_telegram_profile_url()
    {
        var result = Build("telegram-profile", new()
        {
            ["target"] = "@quickqr"
        });

        Assert.Equal(QrPayloadType.Messenger, result.Type);
        Assert.Equal("https://t.me/quickqr", result.Payload);
    }

    [Fact]
    public void Build_creates_telegram_bot_start_url()
    {
        var result = Build("telegram-bot", new()
        {
            ["bot"] = "quickqr_bot",
            ["payload"] = "ORD_123"
        });

        Assert.Equal("https://t.me/quickqr_bot?start=ORD_123", result.Payload);
    }

    [Fact]
    public void Build_creates_whatsapp_click_to_chat_url()
    {
        var result = Build("whatsapp", new()
        {
            ["phone"] = "+31 6 12345678",
            ["text"] = "PAIRING TOKEN: ABC123"
        });

        Assert.Equal("https://wa.me/31612345678?text=PAIRING%20TOKEN%3A%20ABC123", result.Payload);
    }

    [Fact]
    public void Build_creates_slack_app_redirect_url()
    {
        var result = Build("slack", new()
        {
            ["team"] = "T123",
            ["channel"] = "C456"
        });

        Assert.Equal("https://slack.com/app_redirect?team=T123&channel=C456", result.Payload);
    }

    [Fact]
    public void Build_creates_teams_chat_url()
    {
        var result = Build("teams", new()
        {
            ["mode"] = "Chat",
            ["users"] = "user@example.com",
            ["message"] = "Hello Teams"
        });

        Assert.Equal("https://teams.microsoft.com/l/chat/0/0?users=user%40example.com&message=Hello%20Teams", result.Payload);
    }

    [Fact]
    public void Build_normalizes_cloud_share_link_as_https_content_link()
    {
        var result = Build("cloud-link", new()
        {
            ["url"] = "drive.google.com/file/d/abc"
        });

        Assert.Equal(QrPayloadType.Url, result.Type);
        Assert.Equal("https://drive.google.com/file/d/abc", result.Payload);
        Assert.Contains("native app", result.Warning, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Build_creates_wifi_payload()
    {
        var result = Build("wifi", new()
        {
            ["ssid"] = "OfficeWiFi",
            ["security"] = "WPA",
            ["password"] = "Sup3rSecret!"
        });

        Assert.Equal(QrPayloadType.Wifi, result.Type);
        Assert.Equal("WIFI:T:WPA;S:OfficeWiFi;P:Sup3rSecret!;;", result.Payload);
    }

    [Fact]
    public void Build_creates_vcard_payload()
    {
        var result = Build("vcard", new()
        {
            ["name"] = "Ada Lovelace",
            ["phone"] = "+1 555 0100",
            ["email"] = "ada@example.com",
            ["company"] = "Analytical Engines"
        });

        Assert.Equal(QrPayloadType.VCard, result.Type);
        Assert.Contains("BEGIN:VCARD", result.Payload);
        Assert.Contains("FN:Ada Lovelace", result.Payload);
        Assert.Contains("EMAIL:ada@example.com", result.Payload);
    }

    [Fact]
    public void Build_creates_calendar_payload()
    {
        var result = Build("calendar", new()
        {
            ["summary"] = "Demo",
            ["startsAt"] = "20260615T090000Z",
            ["endsAt"] = "20260615T100000Z",
            ["location"] = "Amsterdam",
            ["description"] = "QR review"
        });

        Assert.Equal(QrPayloadType.Custom, result.Type);
        Assert.Contains("BEGIN:VCALENDAR", result.Payload);
        Assert.Contains("SUMMARY:Demo", result.Payload);
        Assert.Contains("DTSTART:20260615T090000Z", result.Payload);
        Assert.Contains("DTEND:20260615T100000Z", result.Payload);
    }

    private QrTemplateBuildResult Build(string templateId, Dictionary<string, string> fields)
    {
        return _builder.Build(new QrTemplateBuildRequest
        {
            TemplateId = templateId,
            Fields = fields
        });
    }
}
