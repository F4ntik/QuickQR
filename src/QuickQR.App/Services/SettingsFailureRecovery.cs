using QuickQR.Core.Models;

namespace QuickQR.App.Services;

internal static class SettingsFailureRecovery
{
    public static void RestorePreviousHotkey(AppSettings previousSettings, AppSettings currentSettings)
    {
        ArgumentNullException.ThrowIfNull(previousSettings);
        ArgumentNullException.ThrowIfNull(currentSettings);

        currentSettings.Hotkey = previousSettings.Hotkey;
    }
}
