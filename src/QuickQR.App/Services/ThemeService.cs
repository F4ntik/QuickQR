using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace QuickQR.App.Services;

public sealed class ThemeService
{
    private static readonly Dictionary<string, string> LightPalette = new(StringComparer.Ordinal)
    {
        ["AppBackgroundBrush"] = "#F3F7FC",
        ["CardBackgroundBrush"] = "#FFFFFF",
        ["SoftPanelBrush"] = "#F8FBFF",
        ["BorderBrushSoft"] = "#D8E2F1",
        ["BorderBrushStrong"] = "#BFD0E6",
        ["PrimaryBrush"] = "#1E63E9",
        ["PrimaryHoverBrush"] = "#1858D8",
        ["PrimarySoftBrush"] = "#EAF2FF",
        ["PrimarySubtleBrush"] = "#F4F8FF",
        ["TextBrush"] = "#0F172A",
        ["MutedTextBrush"] = "#526174",
        ["SuccessBrush"] = "#16A34A",
        ["SuccessSoftBrush"] = "#E9F9EF",
        ["DangerBrush"] = "#DC2626",
        ["DangerSoftBrush"] = "#FEECEC"
    };

    private static readonly Dictionary<string, string> DarkPalette = new(StringComparer.Ordinal)
    {
        ["AppBackgroundBrush"] = "#111827",
        ["CardBackgroundBrush"] = "#182235",
        ["SoftPanelBrush"] = "#202B40",
        ["BorderBrushSoft"] = "#304055",
        ["BorderBrushStrong"] = "#465B75",
        ["PrimaryBrush"] = "#5C8DFF",
        ["PrimaryHoverBrush"] = "#7AA2FF",
        ["PrimarySoftBrush"] = "#1F335A",
        ["PrimarySubtleBrush"] = "#17243B",
        ["TextBrush"] = "#F8FAFC",
        ["MutedTextBrush"] = "#B7C3D0",
        ["SuccessBrush"] = "#4ADE80",
        ["SuccessSoftBrush"] = "#163625",
        ["DangerBrush"] = "#FB7185",
        ["DangerSoftBrush"] = "#3B1D26"
    };

    public void Apply(string? theme)
    {
        var normalized = Normalize(theme);
        var palette = normalized == "Dark" ? DarkPalette : LightPalette;
        foreach (var item in palette)
        {
            SetBrush(item.Key, item.Value);
        }
    }

    public static string Normalize(string? theme)
    {
        if (string.Equals(theme, "Dark", StringComparison.OrdinalIgnoreCase))
        {
            return "Dark";
        }

        if (string.Equals(theme, "Light", StringComparison.OrdinalIgnoreCase))
        {
            return "Light";
        }

        return IsWindowsLightTheme() ? "Light" : "Dark";
    }

    private static void SetBrush(string resourceKey, string color)
    {
        if (System.Windows.Application.Current.Resources[resourceKey] is SolidColorBrush brush)
        {
            var nextColor = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(color);
            if (brush.IsFrozen)
            {
                System.Windows.Application.Current.Resources[resourceKey] = new SolidColorBrush(nextColor);
                return;
            }

            brush.Color = nextColor;
        }
    }

    private static bool IsWindowsLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is not int value || value != 0;
        }
        catch
        {
            return true;
        }
    }
}
