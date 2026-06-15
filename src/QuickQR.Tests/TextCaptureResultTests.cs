using QuickQR.App.Services;

namespace QuickQR.Tests;

public sealed class TextCaptureResultTests
{
    [Fact]
    public void StatusMessage_describes_ui_automation_capture()
    {
        var result = TextCaptureResult.Success("hello", TextCaptureMethod.UiAutomation);

        Assert.Equal("Текст получен через UI Automation.", result.StatusMessage);
    }

    [Fact]
    public void StatusMessage_describes_clipboard_fallback_capture()
    {
        var result = TextCaptureResult.Success("hello", TextCaptureMethod.ClipboardFallback);

        Assert.Equal("Текст получен через буфер обмена.", result.StatusMessage);
    }

    [Fact]
    public void StatusMessage_describes_terminal_clipboard_fallback_capture()
    {
        var result = TextCaptureResult.Success("hello", TextCaptureMethod.TerminalClipboardFallback);

        Assert.Equal("Текст получен из терминала через буфер обмена.", result.StatusMessage);
    }

    [Fact]
    public void StatusMessage_describes_missing_selection()
    {
        var result = TextCaptureResult.Empty();

        Assert.Equal("Не удалось получить выделенный текст: приложение не отдало выделение через UI Automation и не скопировало его через Ctrl+C.", result.StatusMessage);
    }
}
