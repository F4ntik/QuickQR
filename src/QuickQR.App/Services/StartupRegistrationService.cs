using System.Diagnostics;
using Microsoft.Win32;

namespace QuickQR.App.Services;

public sealed class StartupRegistrationService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "QuickQR";

    public void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
            ?? Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);

        if (enabled)
        {
            key.SetValue(ValueName, Quote(Process.GetCurrentProcess().MainModule?.FileName ?? Environment.ProcessPath ?? string.Empty));
            return;
        }

        key.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    public bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
        return key?.GetValue(ValueName) is string value && !string.IsNullOrWhiteSpace(value);
    }

    private static string Quote(string path)
    {
        return string.IsNullOrWhiteSpace(path) ? string.Empty : "\"" + path.Trim('"') + "\"";
    }
}
