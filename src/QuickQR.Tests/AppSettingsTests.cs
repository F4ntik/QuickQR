using QuickQR.Core.Models;

namespace QuickQR.Tests;

public sealed class AppSettingsTests
{
    [Fact]
    public void Default_qr_zoom_size_is_560_pixels()
    {
        var settings = new AppSettings();

        Assert.Equal(560, settings.QrZoomSize);
    }
}
