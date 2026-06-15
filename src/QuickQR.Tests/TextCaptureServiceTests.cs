using QuickQR.App.Services;

namespace QuickQR.Tests;

public sealed class TextCaptureServiceTests
{
    [Theory]
    [InlineData("WindowsTerminal")]
    [InlineData("WindowsTerminal.exe")]
    [InlineData("OpenConsole")]
    [InlineData("conhost")]
    [InlineData("cmd")]
    [InlineData("powershell")]
    [InlineData("pwsh")]
    public void IsKnownTerminalProcess_returns_true_for_supported_terminals(string processName)
    {
        Assert.True(TextCaptureService.IsKnownTerminalProcess(processName));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("chrome")]
    [InlineData("notepad")]
    [InlineData("devenv")]
    public void IsKnownTerminalProcess_returns_false_for_non_terminals(string? processName)
    {
        Assert.False(TextCaptureService.IsKnownTerminalProcess(processName));
    }

    [Fact]
    public void SelectClipboardCopyStrategy_uses_terminal_strategy_for_terminal_process()
    {
        Assert.Equal(ClipboardCopyStrategy.Terminal, TextCaptureService.SelectClipboardCopyStrategy("pwsh"));
    }

    [Fact]
    public void SelectClipboardCopyStrategy_uses_standard_strategy_for_non_terminal_process()
    {
        Assert.Equal(ClipboardCopyStrategy.Standard, TextCaptureService.SelectClipboardCopyStrategy("chrome"));
    }

    [Fact]
    public void ModifierVirtualKeysForCapture_includes_ctrl_shift_alt_and_windows_keys()
    {
        var keys = TextCaptureService.ModifierVirtualKeysForCapture;

        Assert.Contains((ushort)0x11, keys);
        Assert.Contains((ushort)0x10, keys);
        Assert.Contains((ushort)0x12, keys);
        Assert.Contains((ushort)0x5B, keys);
        Assert.Contains((ushort)0x5C, keys);
    }
}
