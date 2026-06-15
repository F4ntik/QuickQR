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
}
