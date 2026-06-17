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

    [Theory]
    [InlineData(1409, "Горячая клавиша уже занята другим приложением.")]
    [InlineData(1400, "Не удалось зарегистрировать горячую клавишу: окно приложения еще не готово.")]
    [InlineData(5, "Не удалось зарегистрировать горячую клавишу: Windows отказала в доступе.")]
    [InlineData(0, "Не удалось зарегистрировать горячую клавишу.")]
    [InlineData(12345, "Не удалось зарегистрировать горячую клавишу. Код Win32: 12345.")]
    public void MapRegistrationError_returns_actionable_message(int errorCode, string expected)
    {
        Assert.Equal(expected, HotkeyService.MapRegistrationError(errorCode));
    }
}
