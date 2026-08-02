using QuickQR.Core.Models;
using QuickQR.App.Services;

namespace QuickQR.Tests;

public sealed class AppSettingsTests
{
    [Fact]
    public void Default_qr_zoom_size_is_560_pixels()
    {
        var settings = new AppSettings();

        Assert.Equal(560, settings.QrZoomSize);
    }

    [Fact]
    public void RestorePreviousHotkey_preserves_other_accepted_settings()
    {
        var previous = new AppSettings { Hotkey = "Ctrl+Shift+Q", Theme = "System" };
        var current = new AppSettings { Hotkey = "Ctrl+Alt+Q", Theme = "Dark", AlwaysOnTop = true };

        SettingsFailureRecovery.RestorePreviousHotkey(previous, current);

        Assert.Equal("Ctrl+Shift+Q", current.Hotkey);
        Assert.Equal("Dark", current.Theme);
        Assert.True(current.AlwaysOnTop);
    }
}
