using QuickQR.Core.Generation;

namespace QuickQR.Tests;

public sealed class QrGenerationTests
{
    [Fact]
    public void GeneratePng_ReturnsPngBytes()
    {
        var service = new QrGeneratorService();

        var bytes = service.GeneratePng("Привет");

        Assert.True(bytes.Length > 8);
        Assert.Equal(0x89, bytes[0]);
        Assert.Equal((byte)'P', bytes[1]);
        Assert.Equal((byte)'N', bytes[2]);
        Assert.Equal((byte)'G', bytes[3]);
    }

    [Fact]
    public void GenerateSvg_ReturnsSvgText()
    {
        var service = new QrGeneratorService();

        var svg = service.GenerateSvg("Привет");

        Assert.Contains("<svg", svg, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(150, "Хорошая")]
    [InlineData(151, "Средняя")]
    [InlineData(501, "Плохая")]
    [InlineData(1001, "Слишком много текста")]
    public void GetReadability_ReturnsExpectedStatus(int length, string expected)
    {
        var service = new QrReadabilityService();

        var result = service.GetReadability(new string('x', length));

        Assert.Equal(expected, result);
    }
}
