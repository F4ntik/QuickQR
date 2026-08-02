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

    [Theory]
    [InlineData("Discord")]
    [InlineData("Discord.exe")]
    [InlineData("DiscordCanary")]
    [InlineData("DiscordPTB")]
    [InlineData("steam")]
    [InlineData("steamwebhelper")]
    [InlineData("steamwebhelper.exe")]
    public void ShouldSkipUiAutomation_returns_true_for_apps_with_unreliable_automation(string processName)
    {
        Assert.True(TextCaptureService.ShouldSkipUiAutomation(processName));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("chrome")]
    [InlineData("notepad")]
    [InlineData("pwsh")]
    public void ShouldSkipUiAutomation_returns_false_for_other_apps(string? processName)
    {
        Assert.False(TextCaptureService.ShouldSkipUiAutomation(processName));
    }

    [Fact]
    public void CopyShortcutSequencesForStrategy_adds_ctrl_insert_retry_for_standard_copy()
    {
        var shortcuts = TextCaptureService.CopyShortcutSequencesForStrategy(ClipboardCopyStrategy.Standard);

        Assert.Equal(2, shortcuts.Count);
        Assert.Equal([(ushort)0x11, (ushort)0x43], shortcuts[0]);
        Assert.Equal([(ushort)0x11, (ushort)0x2D], shortcuts[1]);
    }

    [Fact]
    public void CopyShortcutSequencesForStrategy_keeps_terminal_copy_shortcut_separate()
    {
        var shortcuts = TextCaptureService.CopyShortcutSequencesForStrategy(ClipboardCopyStrategy.Terminal);

        Assert.Single(shortcuts);
        Assert.Equal([(ushort)0x11, (ushort)0x10, (ushort)0x43], shortcuts[0]);
    }

    [Fact]
    public void UsesExtendedScanCode_marks_insert_as_extended()
    {
        Assert.True(TextCaptureService.UsesExtendedScanCode(0x2D));
        Assert.False(TextCaptureService.UsesExtendedScanCode(0x43));
    }

    [Fact]
    public void CopyShortcutDispatchModesForCapture_keeps_legacy_fallback_last()
    {
        var modes = TextCaptureService.CopyShortcutDispatchModesForCapture;

        Assert.Equal(
            [
                CopyShortcutDispatchMode.VirtualKey,
                CopyShortcutDispatchMode.ScanCode,
                CopyShortcutDispatchMode.LegacyVirtualKey
            ],
            modes);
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

    [Fact]
    public void VirtualKeysForCaptureRelease_includes_trigger_key()
    {
        var keys = TextCaptureService.VirtualKeysForCaptureRelease(0x51);

        Assert.Contains((ushort)0x11, keys);
        Assert.Contains((ushort)0x10, keys);
        Assert.Contains((ushort)0x51, keys);
    }

    [Fact]
    public void VirtualKeysForCaptureRelease_does_not_duplicate_modifier_trigger_key()
    {
        var keys = TextCaptureService.VirtualKeysForCaptureRelease(0x11);

        Assert.Equal(TextCaptureService.ModifierVirtualKeysForCapture.Count, keys.Count);
        Assert.Single(keys, key => key == 0x11);
    }

    [Fact]
    public void ShouldAcceptCopiedText_rejects_marker_text_even_when_sequence_changes()
    {
        var accepted = TextCaptureService.ShouldAcceptCopiedText("marker", "marker", 10, 11);

        Assert.False(accepted);
    }

    [Fact]
    public void ShouldAcceptCopiedText_waits_when_clipboard_sequence_has_not_changed()
    {
        var accepted = TextCaptureService.ShouldAcceptCopiedText("marker", "old text", 10, 10);

        Assert.False(accepted);
    }

    [Fact]
    public void ShouldAcceptCopiedText_accepts_text_after_clipboard_sequence_changes()
    {
        var accepted = TextCaptureService.ShouldAcceptCopiedText("marker", "selected text", 10, 11);

        Assert.True(accepted);
    }

    [Fact]
    public void ShouldAcceptCopiedText_keeps_old_behavior_when_sequence_number_is_unavailable()
    {
        var accepted = TextCaptureService.ShouldAcceptCopiedText("marker", "selected text", 0, 0);

        Assert.True(accepted);
    }

    [Fact]
    public async Task WaitForCopiedTextAsync_returns_empty_after_timeout_when_clipboard_does_not_change()
    {
        var ticks = 0L;
        var readCount = 0;

        var result = await TextCaptureService.WaitForCopiedTextAsync(
            "marker",
            markerSequenceNumber: 10,
            getTickCount: () => ticks,
            getClipboardSequenceNumber: () => 10,
            getClipboardTextAsync: _ =>
            {
                readCount++;
                return Task.FromResult("old text");
            },
            delayAsync: (delay, _) =>
            {
                ticks += delay;
                return Task.CompletedTask;
            },
            timeoutMilliseconds: 90,
            pollIntervalMilliseconds: 30);

        Assert.Equal(string.Empty, result);
        Assert.Equal(3, readCount);
    }

    [Fact]
    public async Task WaitForCopiedTextAsync_observes_cancellation()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            TextCaptureService.WaitForCopiedTextAsync(
                "marker",
                markerSequenceNumber: 10,
                getTickCount: () => 0,
                getClipboardSequenceNumber: () => 10,
                getClipboardTextAsync: _ => Task.FromResult("old text"),
                delayAsync: (_, _) => Task.CompletedTask,
                timeoutMilliseconds: 90,
                pollIntervalMilliseconds: 30,
                cancellation.Token));
    }

    [Fact]
    public async Task WaitForCaptureKeysReleasedAsync_stops_after_timeout_while_keys_remain_down()
    {
        var ticks = 0L;
        var delayCount = 0;

        await TextCaptureService.WaitForCaptureKeysReleasedAsync(
            triggerVirtualKey: 0x51,
            getTickCount: () => ticks,
            isKeyDown: _ => true,
            delayAsync: (delay, _) =>
            {
                delayCount++;
                ticks += delay;
                return Task.CompletedTask;
            },
            timeoutMilliseconds: 90,
            pollIntervalMilliseconds: 30);

        Assert.Equal(3, delayCount);
    }

    [Fact]
    public async Task WaitForCaptureKeysReleasedAsync_observes_cancellation()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<TaskCanceledException>(() =>
            TextCaptureService.WaitForCaptureKeysReleasedAsync(
                triggerVirtualKey: 0x51,
                getTickCount: () => 0,
                isKeyDown: _ => true,
                delayAsync: (_, token) => Task.Delay(1, token),
                timeoutMilliseconds: 90,
                pollIntervalMilliseconds: 30,
                cancellation.Token));
    }

    [Fact]
    public void BuildClipboardCaptureResult_does_not_report_success_when_cleanup_failed()
    {
        var result = TextCaptureService.BuildClipboardCaptureResult(
            new CopyShortcutCaptureResult("selected", true),
            ClipboardCopyStrategy.Standard,
            new InvalidOperationException("restore failed"));

        Assert.True(result.HasText);
        Assert.Equal(TextCaptureMethod.None, result.Method);
        Assert.NotNull(result.ErrorMessage);
        Assert.NotEqual(TextCaptureMethod.ClipboardFallback, result.Method);
    }
}
