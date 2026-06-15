using System.Windows.Input;
using QuickQR.App.Services;

namespace QuickQR.Tests;

public sealed class HotkeyGestureTests
{
    [Fact]
    public void TryParse_normalizes_ctrl_shift_letter()
    {
        var parsed = HotkeyGesture.TryParse("control + shift + q", out var gesture, out var error);

        Assert.True(parsed, error);
        Assert.NotNull(gesture);
        Assert.Equal("Ctrl+Shift+Q", gesture.DisplayText);
        Assert.Equal(HotkeyGesture.ModControl | HotkeyGesture.ModShift, gesture.Modifiers);
    }

    [Fact]
    public void TryParse_supports_function_keys()
    {
        var parsed = HotkeyGesture.TryParse("Ctrl+Alt+F12", out var gesture, out var error);

        Assert.True(parsed, error);
        Assert.NotNull(gesture);
        Assert.Equal("Ctrl+Alt+F12", gesture.DisplayText);
    }

    [Fact]
    public void TryParse_rejects_letter_without_safe_modifier()
    {
        var parsed = HotkeyGesture.TryParse("Shift+Q", out var gesture, out var error);

        Assert.False(parsed);
        Assert.Null(gesture);
        Assert.Equal("Добавьте Ctrl, Alt или Win, чтобы комбинация не мешала вводу текста.", error);
    }

    [Fact]
    public void TryFromKeyEvent_builds_display_text_from_modifiers()
    {
        var parsed = HotkeyGesture.TryFromKeyEvent(Key.K, ModifierKeys.Control | ModifierKeys.Alt, out var gesture, out var error);

        Assert.True(parsed, error);
        Assert.NotNull(gesture);
        Assert.Equal("Ctrl+Alt+K", gesture.DisplayText);
    }
}
