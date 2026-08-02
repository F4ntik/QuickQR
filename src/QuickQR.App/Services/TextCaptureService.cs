using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using Clipboard = System.Windows.Clipboard;
using IDataObject = System.Windows.IDataObject;

namespace QuickQR.App.Services;

public enum TextCaptureMethod
{
    UiAutomation,
    ClipboardFallback,
    TerminalClipboardFallback,
    None
}

public sealed record TextCaptureResult(string Text, TextCaptureMethod Method, string? ErrorMessage)
{
    public bool HasText => !string.IsNullOrWhiteSpace(Text);

    public string StatusMessage => Method switch
    {
        TextCaptureMethod.UiAutomation => "Текст получен через UI Automation.",
        TextCaptureMethod.ClipboardFallback => "Текст получен через буфер обмена.",
        TextCaptureMethod.TerminalClipboardFallback => "Текст получен из терминала через буфер обмена.",
        _ when !string.IsNullOrWhiteSpace(ErrorMessage) => ErrorMessage,
        _ => "Не удалось получить выделенный текст: приложение не отдало выделение через UI Automation и не скопировало его через Ctrl+C."
    };

    public static TextCaptureResult Success(string text, TextCaptureMethod method) => new(text, method, null);

    public static TextCaptureResult Empty(string? errorMessage = null) => new(string.Empty, TextCaptureMethod.None, errorMessage);
}

public sealed class TextCaptureService
{
    private readonly UiAutomationSingleFlight _uiAutomationSingleFlight = new();
    private const int CaptureTimeoutMilliseconds = 900;
    private const int UiAutomationTimeoutMilliseconds = 350;
    private const int PollIntervalMilliseconds = 45;
    private const int ForegroundStabilizationDelayMilliseconds = 80;
    private const int ModifierReleaseTimeoutMilliseconds = 1200;
    private static readonly TimeSpan ClipboardRetryDelay = TimeSpan.FromMilliseconds(25);
    private static readonly string[] UiAutomationSkipProcesses =
    [
        "discord",
        "discordcanary",
        "discordptb",
        "steam",
        "steamwebhelper"
    ];

    private static readonly ushort[][] StandardCopyShortcutSequences =
    [
        [VirtualKey.Control, VirtualKey.C],
        [VirtualKey.Control, VirtualKey.Insert]
    ];

    private static readonly ushort[][] TerminalCopyShortcutSequences =
    [
        [VirtualKey.Control, VirtualKey.Shift, VirtualKey.C]
    ];

    private static readonly ushort[] ModifierVirtualKeys =
    [
        VirtualKey.Control,
        VirtualKey.LeftControl,
        VirtualKey.RightControl,
        VirtualKey.Shift,
        VirtualKey.LeftShift,
        VirtualKey.RightShift,
        VirtualKey.Alt,
        VirtualKey.LeftAlt,
        VirtualKey.RightAlt,
        VirtualKey.LeftWindows,
        VirtualKey.RightWindows
    ];

    internal static IReadOnlyList<ushort> ModifierVirtualKeysForCapture => ModifierVirtualKeys;

    public async Task<TextCaptureResult> CaptureSelectedTextAsync(
        bool restoreClipboard,
        ushort? triggerVirtualKey = null,
        CancellationToken cancellationToken = default)
    {
        var foregroundWindow = GetForegroundWindow();
        var foregroundProcessName = GetForegroundProcessName(foregroundWindow);

        if (!ShouldSkipUiAutomation(foregroundProcessName))
        {
            var automationText = await TryCaptureSelectedTextWithUiAutomationAsync(foregroundWindow, cancellationToken).ConfigureAwait(true);
            if (!string.IsNullOrWhiteSpace(automationText))
            {
                return TextCaptureResult.Success(automationText, TextCaptureMethod.UiAutomation);
            }
        }

        return await CaptureWithClipboardFallbackAsync(
            foregroundWindow,
            foregroundProcessName,
            restoreClipboard,
            triggerVirtualKey,
            cancellationToken).ConfigureAwait(true);
    }

    private Task<string> TryCaptureSelectedTextWithUiAutomationAsync(
        IntPtr foregroundWindow,
        CancellationToken cancellationToken)
    {
        return _uiAutomationSingleFlight.TryRunAsync(
            () => StartUiAutomationCapture(foregroundWindow),
            TimeSpan.FromMilliseconds(UiAutomationTimeoutMilliseconds),
            cancellationToken);
    }

    private static Task<string> StartUiAutomationCapture(IntPtr foregroundWindow)
    {
        var completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                completion.TrySetResult(TryCaptureSelectedTextWithUiAutomation(foregroundWindow));
            }
            catch
            {
                completion.TrySetResult(string.Empty);
            }
        })
        {
            IsBackground = true,
            Name = "QuickQR UI Automation text capture"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        return completion.Task;
    }

    private static string TryCaptureSelectedTextWithUiAutomation(IntPtr foregroundWindow)
    {
        try
        {
            var focusedText = TryGetSelectedText(AutomationElement.FocusedElement);
            if (!string.IsNullOrWhiteSpace(focusedText))
            {
                return focusedText;
            }

            if (foregroundWindow == IntPtr.Zero)
            {
                return string.Empty;
            }

            var rootElement = AutomationElement.FromHandle(foregroundWindow);
            var rootText = TryGetSelectedText(rootElement);
            if (!string.IsNullOrWhiteSpace(rootText))
            {
                return rootText;
            }

            var textElements = rootElement.FindAll(
                TreeScope.Descendants,
                new PropertyCondition(AutomationElement.IsTextPatternAvailableProperty, true));

            foreach (AutomationElement textElement in textElements)
            {
                var selectedText = TryGetSelectedText(textElement);
                if (!string.IsNullOrWhiteSpace(selectedText))
                {
                    return selectedText;
                }
            }

            return string.Empty;
        }
        catch (ElementNotAvailableException)
        {
            return string.Empty;
        }
        catch (InvalidOperationException)
        {
            return string.Empty;
        }
        catch (COMException)
        {
            return string.Empty;
        }
    }

    private static string TryGetSelectedText(AutomationElement? element)
    {
        try
        {
            if (element is null ||
                !element.TryGetCurrentPattern(TextPattern.Pattern, out var patternObject) ||
                patternObject is not TextPattern textPattern)
            {
                return string.Empty;
            }

            var ranges = textPattern.GetSelection();
            if (ranges is null || ranges.Length == 0)
            {
                return string.Empty;
            }

            return string.Concat(ranges.Select(range => range.GetText(-1)));
        }
        catch (ElementNotAvailableException)
        {
            return string.Empty;
        }
        catch (InvalidOperationException)
        {
            return string.Empty;
        }
        catch (COMException)
        {
            return string.Empty;
        }
    }

    private static async Task<TextCaptureResult> CaptureWithClipboardFallbackAsync(
        IntPtr foregroundWindow,
        string? foregroundProcessName,
        bool restoreClipboard,
        ushort? triggerVirtualKey,
        CancellationToken cancellationToken)
    {
        try
        {
            var copyStrategy = SelectClipboardCopyStrategy(foregroundProcessName);
            uint markerSequenceNumber = 0;
            string? ownedClipboardText = null;
            var execution = await ClipboardCaptureTransaction.ExecuteAsync(
                restoreClipboard,
                GetClipboardSnapshotWithRetryAsync,
                async (marker, token) =>
                {
                    try
                    {
                        await SetClipboardTextWithRetryAsync(marker, token).ConfigureAwait(true);
                    }
                    finally
                    {
                        ownedClipboardText = marker;
                        markerSequenceNumber = GetClipboardSequenceNumber();
                    }
                },
                (data, token) => SetClipboardDataObjectWithRetryAsync((IDataObject)data, token),
                ClearClipboardWithRetryAsync,
                (marker, token) => IsClipboardOwnedAsync(
                    marker,
                    markerSequenceNumber,
                    ownedClipboardText,
                    token),
                async (marker, token) =>
                {
                    var sequenceNumber = markerSequenceNumber;
                    await WaitForCaptureKeysReleasedAsync(triggerVirtualKey, token).ConfigureAwait(true);
                    return await CaptureWithCopyShortcutsAsync(
                        foregroundWindow,
                        marker,
                        sequenceNumber,
                        copyStrategy,
                        token,
                        (text, sequence) =>
                        {
                            ownedClipboardText = text;
                            markerSequenceNumber = sequence;
                        }).ConfigureAwait(true);
                },
                result => !string.IsNullOrWhiteSpace(result.Text),
                cancellationToken).ConfigureAwait(true);

            var copyResult = execution.Value;
            return BuildClipboardCaptureResult(copyResult, copyStrategy, execution.CleanupException);
        }
        catch (ClipboardSnapshotUnavailableException)
        {
            return TextCaptureResult.Empty("Буфер обмена временно недоступен. Повторите попытку.");
        }
        catch (COMException)
        {
            return TextCaptureResult.Empty("Буфер обмена временно недоступен. Повторите попытку.");
        }
        catch (ExternalException)
        {
            return TextCaptureResult.Empty("Буфер обмена временно недоступен. Повторите попытку.");
        }
    }

    internal static TextCaptureResult BuildClipboardCaptureResult(
        CopyShortcutCaptureResult copyResult,
        ClipboardCopyStrategy copyStrategy,
        Exception? cleanupException)
    {
        if (cleanupException is not null)
        {
            var message = string.IsNullOrWhiteSpace(copyResult.Text)
                ? "Не удалось получить выделенный текст; буфер обмена не удалось полностью восстановить."
                : "Текст получен, но буфер обмена не удалось полностью восстановить.";
            return new TextCaptureResult(copyResult.Text, TextCaptureMethod.None, message);
        }

        return string.IsNullOrWhiteSpace(copyResult.Text)
            ? TextCaptureResult.Empty(
                copyResult.AnyShortcutSent
                    ? null
                    : "Windows не разрешил QuickQR отправить команду копирования в это приложение.")
            : TextCaptureResult.Success(
                copyResult.Text,
                copyStrategy == ClipboardCopyStrategy.Terminal
                    ? TextCaptureMethod.TerminalClipboardFallback
                    : TextCaptureMethod.ClipboardFallback);
    }

    private static async Task<CopyShortcutCaptureResult> CaptureWithCopyShortcutsAsync(
        IntPtr foregroundWindow,
        string marker,
        uint markerSequenceNumber,
        ClipboardCopyStrategy copyStrategy,
        CancellationToken cancellationToken,
        Action<string, uint>? onClipboardStateChanged = null)
    {
        var shortcutSequences = CopyShortcutSequencesForStrategy(copyStrategy);
        var isFirstAttempt = true;
        var anyShortcutSent = false;

        foreach (var shortcutSequence in shortcutSequences)
        {
            foreach (var dispatchMode in CopyShortcutDispatchModes)
            {
                if (isFirstAttempt)
                {
                    isFirstAttempt = false;
                }
                else
                {
                    await SetClipboardMarkerWithOwnershipAsync(
                        marker,
                        SetClipboardTextWithRetryAsync,
                        GetClipboardSequenceNumber,
                        (text, sequence) =>
                        {
                            markerSequenceNumber = sequence;
                            onClipboardStateChanged?.Invoke(text, sequence);
                        },
                        cancellationToken).ConfigureAwait(true);
                }

                await FocusCaptureTargetAsync(foregroundWindow, cancellationToken).ConfigureAwait(true);
                if (!TrySendShortcut(shortcutSequence, dispatchMode))
                {
                    continue;
                }

                anyShortcutSent = true;
                var text = await WaitForCopiedTextAsync(marker, markerSequenceNumber, cancellationToken).ConfigureAwait(true);
                if (!string.IsNullOrWhiteSpace(text))
                {
                    onClipboardStateChanged?.Invoke(text, GetClipboardSequenceNumber());
                    return new CopyShortcutCaptureResult(text, anyShortcutSent);
                }
            }
        }

        return new CopyShortcutCaptureResult(string.Empty, anyShortcutSent);
    }

    private static async Task FocusCaptureTargetAsync(IntPtr foregroundWindow, CancellationToken cancellationToken)
    {
        if (foregroundWindow == IntPtr.Zero)
        {
            return;
        }

        SetForegroundWindow(foregroundWindow);
        await Task.Delay(ForegroundStabilizationDelayMilliseconds, cancellationToken).ConfigureAwait(true);
    }

    private static async Task WaitForCaptureKeysReleasedAsync(ushort? triggerVirtualKey, CancellationToken cancellationToken)
    {
        await WaitForCaptureKeysReleasedAsync(
            triggerVirtualKey,
            () => Environment.TickCount64,
            IsKeyDown,
            static (delay, token) => Task.Delay(delay, token),
            ModifierReleaseTimeoutMilliseconds,
            PollIntervalMilliseconds,
            cancellationToken).ConfigureAwait(true);
    }

    internal static async Task WaitForCaptureKeysReleasedAsync(
        ushort? triggerVirtualKey,
        Func<long> getTickCount,
        Func<ushort, bool> isKeyDown,
        Func<int, CancellationToken, Task> delayAsync,
        int timeoutMilliseconds,
        int pollIntervalMilliseconds,
        CancellationToken cancellationToken = default)
    {
        var started = getTickCount();
        var keysToWaitFor = VirtualKeysForCaptureRelease(triggerVirtualKey);
        while (keysToWaitFor.Any(isKeyDown))
        {
            if (getTickCount() - started >= timeoutMilliseconds)
            {
                break;
            }

            await delayAsync(pollIntervalMilliseconds, cancellationToken).ConfigureAwait(true);
        }
    }

    internal static IReadOnlyList<ushort> VirtualKeysForCaptureRelease(ushort? triggerVirtualKey)
    {
        if (triggerVirtualKey is null || ModifierVirtualKeys.Contains(triggerVirtualKey.Value))
        {
            return ModifierVirtualKeys;
        }

        return [.. ModifierVirtualKeys, triggerVirtualKey.Value];
    }

    internal static ClipboardCopyStrategy SelectClipboardCopyStrategy(string? processName)
    {
        return IsKnownTerminalProcess(processName)
            ? ClipboardCopyStrategy.Terminal
            : ClipboardCopyStrategy.Standard;
    }

    internal static IReadOnlyList<ushort[]> CopyShortcutSequencesForStrategy(ClipboardCopyStrategy copyStrategy)
    {
        return copyStrategy == ClipboardCopyStrategy.Terminal
            ? TerminalCopyShortcutSequences
            : StandardCopyShortcutSequences;
    }

    internal static bool ShouldSkipUiAutomation(string? processName)
    {
        var normalized = NormalizeProcessName(processName);
        return normalized is not null && UiAutomationSkipProcesses.Contains(normalized, StringComparer.OrdinalIgnoreCase);
    }

    internal static bool IsKnownTerminalProcess(string? processName)
    {
        var normalized = NormalizeProcessName(processName);

        return normalized is not null &&
               (normalized.Equals("WindowsTerminal", StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals("OpenConsole", StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals("conhost", StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals("cmd", StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals("powershell", StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals("pwsh", StringComparison.OrdinalIgnoreCase));
    }

    private static string? NormalizeProcessName(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName))
        {
            return null;
        }

        return processName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? processName[..^4]
            : processName;
    }

    private static string? GetForegroundProcessName(IntPtr foregroundWindow)
    {
        if (foregroundWindow == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            GetWindowThreadProcessId(foregroundWindow, out var processId);
            if (processId == 0)
            {
                return null;
            }

            using var process = Process.GetProcessById((int)processId);
            return process.ProcessName;
        }
        catch (ArgumentException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    private static async Task<string> WaitForCopiedTextAsync(
        string marker,
        uint markerSequenceNumber,
        CancellationToken cancellationToken)
    {
        return await WaitForCopiedTextAsync(
            marker,
            markerSequenceNumber,
            () => Environment.TickCount64,
            GetClipboardSequenceNumber,
            GetClipboardTextWithRetryAsync,
            static (delay, token) => Task.Delay(delay, token),
            CaptureTimeoutMilliseconds,
            PollIntervalMilliseconds,
            cancellationToken).ConfigureAwait(true);
    }

    internal static async Task<string> WaitForCopiedTextAsync(
        string marker,
        uint markerSequenceNumber,
        Func<long> getTickCount,
        Func<uint> getClipboardSequenceNumber,
        Func<CancellationToken, Task<string>> getClipboardTextAsync,
        Func<int, CancellationToken, Task> delayAsync,
        int timeoutMilliseconds,
        int pollIntervalMilliseconds,
        CancellationToken cancellationToken = default)
    {
        var started = getTickCount();
        while (getTickCount() - started < timeoutMilliseconds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var currentSequenceNumber = getClipboardSequenceNumber();
            var text = await getClipboardTextAsync(cancellationToken).ConfigureAwait(true);
            if (ShouldAcceptCopiedText(marker, text, markerSequenceNumber, currentSequenceNumber))
            {
                return text;
            }

            await delayAsync(pollIntervalMilliseconds, cancellationToken).ConfigureAwait(true);
        }

        return string.Empty;
    }

    internal static bool ShouldAcceptCopiedText(
        string marker,
        string text,
        uint markerSequenceNumber,
        uint currentSequenceNumber)
    {
        if (string.Equals(text, marker, StringComparison.Ordinal))
        {
            return false;
        }

        return markerSequenceNumber == 0 ||
               currentSequenceNumber == 0 ||
               currentSequenceNumber != markerSequenceNumber;
    }

    private static async Task<IDataObject?> GetClipboardDataObjectWithRetryAsync(CancellationToken cancellationToken)
    {
        return await RetryClipboardOperationAsync(() => Clipboard.GetDataObject(), cancellationToken).ConfigureAwait(true);
    }

    private static async Task<ClipboardSnapshot> GetClipboardSnapshotWithRetryAsync(CancellationToken cancellationToken)
    {
        try
        {
            var dataObject = await GetClipboardDataObjectWithRetryAsync(cancellationToken).ConfigureAwait(true);
            return dataObject is null
                ? ClipboardSnapshot.Empty()
                : ClipboardSnapshot.DataObject(dataObject);
        }
        catch (COMException)
        {
            return ClipboardSnapshot.Unavailable();
        }
        catch (ExternalException)
        {
            return ClipboardSnapshot.Unavailable();
        }
    }

    private static async Task<string> GetClipboardTextWithRetryAsync(CancellationToken cancellationToken)
    {
        return await RetryClipboardOperationAsync(
            () => Clipboard.ContainsText() ? Clipboard.GetText() : string.Empty,
            cancellationToken).ConfigureAwait(true);
    }

    private static async Task SetClipboardTextWithRetryAsync(string text, CancellationToken cancellationToken)
    {
        await RetryClipboardActionAsync(() => Clipboard.SetText(text), cancellationToken).ConfigureAwait(true);
    }

    internal static async Task SetClipboardMarkerWithOwnershipAsync(
        string marker,
        Func<string, CancellationToken, Task> setMarkerAsync,
        Func<uint> getClipboardSequenceNumber,
        Action<string, uint> onClipboardStateChanged,
        CancellationToken cancellationToken)
    {
        try
        {
            await setMarkerAsync(marker, cancellationToken).ConfigureAwait(true);
        }
        finally
        {
            onClipboardStateChanged(marker, getClipboardSequenceNumber());
        }
    }

    private static async Task SetClipboardDataObjectWithRetryAsync(IDataObject dataObject, CancellationToken cancellationToken)
    {
        await RetryClipboardActionAsync(() => Clipboard.SetDataObject(dataObject, true), cancellationToken).ConfigureAwait(true);
    }

    private static async Task ClearClipboardWithRetryAsync(CancellationToken cancellationToken)
    {
        await RetryClipboardActionAsync(Clipboard.Clear, cancellationToken).ConfigureAwait(true);
    }

    private static Task<bool> IsClipboardOwnedAsync(
        string marker,
        uint markerSequenceNumber,
        string? expectedClipboardText,
        CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        var currentSequenceNumber = GetClipboardSequenceNumber();
        if (markerSequenceNumber != 0 && currentSequenceNumber == markerSequenceNumber)
        {
            return Task.FromResult(true);
        }

        if (markerSequenceNumber != 0 && currentSequenceNumber != 0)
        {
            return Task.FromResult(false);
        }

        // If the sequence API is unavailable, compare the value we last wrote
        // instead. This still preserves a competing writer with a different
        // value while keeping marker cleanup fail-closed.
        try
        {
            var currentText = Clipboard.ContainsText() ? Clipboard.GetText() : string.Empty;
            return Task.FromResult(expectedClipboardText is not null &&
                                   string.Equals(currentText, expectedClipboardText, StringComparison.Ordinal));
        }
        catch (COMException)
        {
            return Task.FromResult(false);
        }
        catch (ExternalException)
        {
            return Task.FromResult(false);
        }
    }

    private static async Task<T> RetryClipboardOperationAsync<T>(Func<T> operation, CancellationToken cancellationToken)
    {
        const int attempts = 4;
        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                return operation();
            }
            catch (COMException) when (attempt < attempts)
            {
                await Task.Delay(ClipboardRetryDelay, cancellationToken).ConfigureAwait(true);
            }
            catch (ExternalException) when (attempt < attempts)
            {
                await Task.Delay(ClipboardRetryDelay, cancellationToken).ConfigureAwait(true);
            }
        }

        return operation();
    }

    private static async Task RetryClipboardActionAsync(Action action, CancellationToken cancellationToken)
    {
        await RetryClipboardOperationAsync(
            () =>
            {
                action();
                return true;
            },
            cancellationToken).ConfigureAwait(true);
    }

    private static bool TrySendShortcut(IReadOnlyList<ushort> virtualKeys, CopyShortcutDispatchMode dispatchMode)
    {
        if (dispatchMode == CopyShortcutDispatchMode.LegacyVirtualKey)
        {
            SendLegacyShortcut(virtualKeys);
            return true;
        }

        var inputs = new List<INPUT>(virtualKeys.Count * 2);
        foreach (var virtualKey in virtualKeys)
        {
            if (!TryCreateKeyboardInput(virtualKey, false, dispatchMode, out var input))
            {
                return false;
            }

            inputs.Add(input);
        }

        for (var index = virtualKeys.Count - 1; index >= 0; index--)
        {
            if (!TryCreateKeyboardInput(virtualKeys[index], true, dispatchMode, out var input))
            {
                return false;
            }

            inputs.Add(input);
        }

        var inputArray = inputs.ToArray();
        var sent = SendInput((uint)inputArray.Length, inputArray, Marshal.SizeOf<INPUT>());
        if (sent == inputArray.Length)
        {
            return true;
        }

        if (sent > 0)
        {
            ReleaseShortcutKeys(virtualKeys, dispatchMode);
            return true;
        }

        return false;
    }

    private static void SendLegacyShortcut(IReadOnlyList<ushort> virtualKeys)
    {
        try
        {
            foreach (var virtualKey in virtualKeys)
            {
                KeybdEvent((byte)virtualKey, 0, 0, UIntPtr.Zero);
            }
        }
        finally
        {
            for (var index = virtualKeys.Count - 1; index >= 0; index--)
            {
                KeybdEvent((byte)virtualKeys[index], 0, KeyEventKeyUp, UIntPtr.Zero);
            }
        }
    }

    private static void ReleaseShortcutKeys(IReadOnlyList<ushort> virtualKeys, CopyShortcutDispatchMode dispatchMode)
    {
        var inputs = new List<INPUT>(virtualKeys.Count);
        for (var index = virtualKeys.Count - 1; index >= 0; index--)
        {
            if (TryCreateKeyboardInput(virtualKeys[index], true, dispatchMode, out var input))
            {
                inputs.Add(input);
            }
        }

        var inputArray = inputs.ToArray();
        if (inputArray.Length == 0)
        {
            return;
        }

        SendInput((uint)inputArray.Length, inputArray, Marshal.SizeOf<INPUT>());
    }

    private static bool TryCreateKeyboardInput(
        ushort key,
        bool keyUp,
        CopyShortcutDispatchMode dispatchMode,
        out INPUT input)
    {
        input = dispatchMode == CopyShortcutDispatchMode.ScanCode
            ? KeyboardScanCodeInput(key, keyUp)
            : KeyboardVirtualKeyInput(key, keyUp);

        return input.Data.Keyboard.ScanCode != 0 ||
               dispatchMode == CopyShortcutDispatchMode.VirtualKey;
    }

    private static bool IsKeyDown(ushort virtualKey) => (GetAsyncKeyState(virtualKey) & 0x8000) != 0;

    private static INPUT KeyboardVirtualKeyInput(ushort key, bool keyUp)
    {
        return new INPUT
        {
            Type = InputKeyboard,
            Data = new InputUnion
            {
                Keyboard = new KEYBDINPUT
                {
                    VirtualKey = key,
                    ScanCode = 0,
                    Flags = keyUp ? KeyEventKeyUp : 0,
                    Time = 0,
                    ExtraInfo = UIntPtr.Zero
                }
            }
        };
    }

    private static INPUT KeyboardScanCodeInput(ushort key, bool keyUp)
    {
        var scanCode = (ushort)MapVirtualKey(key, MapVirtualKeyVirtualKeyToScanCode);
        var flags = KeyEventScancode;
        if (keyUp)
        {
            flags |= KeyEventKeyUp;
        }

        if (UsesExtendedScanCode(key))
        {
            flags |= KeyEventExtendedKey;
        }

        return new INPUT
        {
            Type = InputKeyboard,
            Data = new InputUnion
            {
                Keyboard = new KEYBDINPUT
                {
                    VirtualKey = 0,
                    ScanCode = scanCode,
                    Flags = flags,
                    Time = 0,
                    ExtraInfo = UIntPtr.Zero
                }
            }
        };
    }

    internal static bool UsesExtendedScanCode(ushort virtualKey)
    {
        return virtualKey is VirtualKey.Insert
            or VirtualKey.Delete
            or VirtualKey.Home
            or VirtualKey.End
            or VirtualKey.PageUp
            or VirtualKey.PageDown
            or VirtualKey.Left
            or VirtualKey.Up
            or VirtualKey.Right
            or VirtualKey.Down
            or VirtualKey.RightControl
            or VirtualKey.RightAlt;
    }

    private const uint InputKeyboard = 1;
    private const uint KeyEventExtendedKey = 0x0001;
    private const uint KeyEventKeyUp = 0x0002;
    private const uint KeyEventScancode = 0x0008;
    private const uint MapVirtualKeyVirtualKeyToScanCode = 0;
    private static readonly CopyShortcutDispatchMode[] CopyShortcutDispatchModes =
    [
        CopyShortcutDispatchMode.VirtualKey,
        CopyShortcutDispatchMode.ScanCode,
        CopyShortcutDispatchMode.LegacyVirtualKey
    ];

    internal static IReadOnlyList<CopyShortcutDispatchMode> CopyShortcutDispatchModesForCapture => CopyShortcutDispatchModes;

    private static class VirtualKey
    {
        public const ushort Control = 0x11;
        public const ushort Shift = 0x10;
        public const ushort Alt = 0x12;
        public const ushort LeftControl = 0xA2;
        public const ushort RightControl = 0xA3;
        public const ushort LeftShift = 0xA0;
        public const ushort RightShift = 0xA1;
        public const ushort LeftAlt = 0xA4;
        public const ushort RightAlt = 0xA5;
        public const ushort LeftWindows = 0x5B;
        public const ushort RightWindows = 0x5C;
        public const ushort C = 0x43;
        public const ushort Insert = 0x2D;
        public const ushort Delete = 0x2E;
        public const ushort Home = 0x24;
        public const ushort End = 0x23;
        public const ushort PageUp = 0x21;
        public const ushort PageDown = 0x22;
        public const ushort Left = 0x25;
        public const ushort Up = 0x26;
        public const ushort Right = 0x27;
        public const ushort Down = 0x28;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint Type;
        public InputUnion Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)]
        public KEYBDINPUT Keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort VirtualKey;
        public ushort ScanCode;
        public uint Flags;
        public uint Time;
        public UIntPtr ExtraInfo;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(ushort virtualKey);

    [DllImport("user32.dll")]
    private static extern uint GetClipboardSequenceNumber();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint numberOfInputs, INPUT[] inputs, int sizeOfInputStructure);

    [DllImport("user32.dll", EntryPoint = "keybd_event")]
    private static extern void KeybdEvent(byte virtualKey, byte scanCode, uint flags, UIntPtr extraInfo);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint code, uint mapType);
}

internal enum ClipboardCopyStrategy
{
    Standard,
    Terminal
}

internal enum CopyShortcutDispatchMode
{
    VirtualKey,
    ScanCode,
    LegacyVirtualKey
}

internal sealed record CopyShortcutCaptureResult(string Text, bool AnyShortcutSent);
