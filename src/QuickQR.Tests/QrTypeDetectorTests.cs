using QuickQR.Core.Detection;
using QuickQR.Core.Models;

namespace QuickQR.Tests;

public sealed class QrTypeDetectorTests
{
    private readonly QrTypeDetector _detector = new();

    [Theory]
    [InlineData("+7 999 123-45-67")]
    [InlineData("8 999 123-45-67")]
    [InlineData("79991234567")]
    public void Detect_ReturnsPhone_ForRussianPhoneFormats(string input)
    {
        var result = _detector.Detect(input);

        Assert.Equal(QrPayloadType.Phone, result.Type);
        Assert.False(result.IsAmbiguous);
    }

    [Fact]
    public void Detect_ReturnsEmail_ForEmailAddress()
    {
        var result = _detector.Detect("client@example.com");

        Assert.Equal(QrPayloadType.Email, result.Type);
        Assert.False(result.IsAmbiguous);
    }

    [Theory]
    [InlineData("example.com")]
    [InlineData("site.ru")]
    [InlineData("sub.domain.org/path")]
    [InlineData("https://example.com/path")]
    public void Detect_ReturnsUrl_ForDomainLikeInput(string input)
    {
        var result = _detector.Detect(input);

        Assert.Equal(QrPayloadType.Url, result.Type);
        Assert.False(result.IsAmbiguous);
    }

    [Fact]
    public void Detect_ReturnsText_ForPlainText()
    {
        var result = _detector.Detect("Привет, это обычный текст");

        Assert.Equal(QrPayloadType.Text, result.Type);
        Assert.False(result.IsAmbiguous);
    }

    [Fact]
    public void Detect_ReturnsDefaultTypeAndAmbiguous_ForShortPhoneLikeInput()
    {
        var result = _detector.Detect("123456789");

        Assert.Equal(QrPayloadType.Text, result.Type);
        Assert.True(result.IsAmbiguous);
    }

    [Theory]
    [InlineData("0612345678")]
    [InlineData("0201234567")]
    [InlineData("123456789012345")]
    public void Detect_DoesNotClassifyAmbiguousLocalNumber_AsPhone(string input)
    {
        var result = _detector.Detect(input);

        Assert.Equal(QrPayloadType.Text, result.Type);
        Assert.True(result.IsAmbiguous);
    }
}
