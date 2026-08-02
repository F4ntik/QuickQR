using QuickQR.Core.Models;
using QuickQR.Core.Payloads;

namespace QuickQR.Tests;

public sealed class QrPayloadBuilderTests
{
    private readonly QrPayloadBuilder _builder = new();

    [Fact]
    public void Build_ReturnsTelPayload_ForPhone()
    {
        var payload = _builder.Build(new QrPayloadRequest
        {
            Type = QrPayloadType.Phone,
            SourceText = "+7 999 123-45-67"
        });

        Assert.Equal("tel:+79991234567", payload);
    }

    [Fact]
    public void Build_NormalizesEightPrefixPhone()
    {
        var payload = _builder.Build(new QrPayloadRequest
        {
            Type = QrPayloadType.Phone,
            SourceText = "8 999 123-45-67"
        });

        Assert.Equal("tel:+79991234567", payload);
    }

    [Theory]
    [InlineData("0612345678")]
    [InlineData("0201234567")]
    [InlineData("123456789012345")]
    public void Build_DoesNotInventCountryCode_ForAmbiguousLocalPhone(string source)
    {
        var payload = _builder.Build(new QrPayloadRequest
        {
            Type = QrPayloadType.Phone,
            SourceText = source
        });

        Assert.Equal(source, payload);
    }

    [Fact]
    public void Build_ReturnsMailtoPayload_ForEmail()
    {
        var payload = _builder.Build(new QrPayloadRequest
        {
            Type = QrPayloadType.Email,
            SourceText = "client@example.com"
        });

        Assert.Equal("mailto:client@example.com", payload);
    }

    [Fact]
    public void Build_ReturnsHttpsPayload_ForUrlWithoutProtocol()
    {
        var payload = _builder.Build(new QrPayloadRequest
        {
            Type = QrPayloadType.Url,
            SourceText = "example.com"
        });

        Assert.Equal("https://example.com", payload);
    }

    [Fact]
    public void Build_KeepsExistingUrlProtocol()
    {
        var payload = _builder.Build(new QrPayloadRequest
        {
            Type = QrPayloadType.Url,
            SourceText = "https://example.com"
        });

        Assert.Equal("https://example.com", payload);
    }

    [Fact]
    public void Build_ReturnsRawPayload_ForTextManualOverride()
    {
        var payload = _builder.Build(new QrPayloadRequest
        {
            Type = QrPayloadType.Text,
            SourceText = "+7 999 123-45-67"
        });

        Assert.Equal("+7 999 123-45-67", payload);
    }

    [Fact]
    public void Build_ReturnsEncodedMailtoPayload_WhenSubjectAndBodyProvided()
    {
        var payload = _builder.Build(new QrPayloadRequest
        {
            Type = QrPayloadType.Email,
            SourceText = "client@example.com",
            Fields = new Dictionary<string, string>
            {
                ["subject"] = "Тема письма",
                ["body"] = "Здравствуйте"
            }
        });

        Assert.Equal("mailto:client@example.com?subject=%D0%A2%D0%B5%D0%BC%D0%B0%20%D0%BF%D0%B8%D1%81%D1%8C%D0%BC%D0%B0&body=%D0%97%D0%B4%D1%80%D0%B0%D0%B2%D1%81%D1%82%D0%B2%D1%83%D0%B9%D1%82%D0%B5", payload);
    }

    [Fact]
    public void Build_ReturnsSmsWithoutBodyUnlessExplicitlyEnabled()
    {
        var payload = _builder.Build(new QrPayloadRequest
        {
            Type = QrPayloadType.Sms,
            SourceText = "+7 999 123-45-67",
            Fields = new Dictionary<string, string>
            {
                ["body"] = "Hello"
            }
        });

        Assert.Equal("sms:+79991234567", payload);
    }

    [Fact]
    public void Build_ReturnsSmsWithBody_WhenExplicitlyEnabled()
    {
        var payload = _builder.Build(new QrPayloadRequest
        {
            Type = QrPayloadType.Sms,
            SourceText = "+7 999 123-45-67",
            Fields = new Dictionary<string, string>
            {
                ["includeBody"] = "true",
                ["body"] = "Hello world"
            }
        });

        Assert.Equal("sms:+79991234567?body=Hello%20world", payload);
    }

    [Fact]
    public void Build_ReturnsGoogleMapsSearchUrl_ForAddress()
    {
        var payload = _builder.Build(new QrPayloadRequest
        {
            Type = QrPayloadType.Address,
            SourceText = "Dam Square, Amsterdam"
        });

        Assert.Equal("https://www.google.com/maps/search/?api=1&query=Dam%20Square%2C%20Amsterdam", payload);
    }
}
