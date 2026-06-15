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
    private const int CaptureTimeoutMilliseconds = 900;
    private const int PollIntervalMilliseconds = 45;
    private const int ForegroundStabilizationDelayMilliseconds = 80;
    private const int ModifierReleaseTimeoutMilliseconds = 1200;
    private static readonly TimeSpan ClipboardRetryDelay = TimeSpan.FromMilliseconds(25);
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

    public async Task<TextCaptureResult> CaptureSelectedTextAsync(bool restoreClipboard, CancellationToken cancellationToken = default)
    {
        var foregroundWindow = GetForegroundWindow();
        var automationText = TryCaptureSelectedTextWithUiAutomation(foregroundWindow);
        if (!string.IsNullOrWhiteSpace(automationText))
        {
            return TextCaptureResult.Success(automationText, TextCaptureMethod.UiAutomation);
        }

        return await CaptureWithClipboardFallbackAsync(foregroundWindow, restoreClipboard, cancellationToken).ConfigureAwait(true);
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
        bool restoreClipboard,
        CancellationToken cancellationToken)
    {
        IDataObject? originalClipboard = null;
        string? marker = null;

        try
        {
            var copyStrategy = SelectClipboardCopyStrategy(GetForegroundProcessName(foregroundWindow));
            originalClipboard = await GetClipboardDataObjectWithRetryAsync(cancellationToken).ConfigureAwait(true);
            marker = "__QuickQR_CAPTURE_MARKER_" + Guid.NewGuid().ToString("N") + "__";
            await SetClipboardTextWithRetryAsync(marker, cancellationToken).ConfigureAwait(true);

            await WaitForModifierKeysReleasedAsync(cancellationToken).ConfigureAwait(true);
            if (foregroundWindow != IntPtr.Zero)
            {
                SetForegroundWindow(foregroundWindow);
                await Task.Delay(ForegroundStabilizationDelayMilliseconds, cancellationToken).ConfigureAwait(true);
            }

            SendCopyShortcut(copyStrategy);
            var text = await WaitForCopiedTextAsync(marker, cancellationToken).ConfigureAwait(true);

            if (restoreClipboard && originalClipboard is not null)
            {
                await SetClipboardDataObjectWithRetryAsync(originalClipboard, cancellationToken).ConfigureAwait(true);
            }
            else if (string.IsNullOrWhiteSpace(text) && originalClipboard is not null)
            {
                await SetClipboardDataObjectWithRetryAsync(originalClipboard, cancellationToken).ConfigureAwait(true);
            }

            return string.IsNullOrWhiteSpace(text)
                ? TextCaptureResult.Empty()
                : TextCaptureResult.Success(
                    text,
                    copyStrategy == ClipboardCopyStrategy.Terminal
                        ? TextCaptureMethod.TerminalClipboardFallback
                        : TextCaptureMethod.ClipboardFallback);
        }
        catch (COMException)
        {
            await RestoreClipboardAfterFailureAsync(originalClipboard, cancellationToken).ConfigureAwait(true);
            return TextCaptureResult.Empty("Буфер обмена временно недоступен. Повторите попытку.");
        }
        catch (ExternalException)
        {
            await RestoreClipboardAfterFailureAsync(originalClipboard, cancellationToken).ConfigureAwait(true);
            return TextCaptureResult.Empty("Буфер обмена временно недоступен. Повторите попытку.");
        }
    }

    private static async Task WaitForModifierKeysReleasedAsync(CancellationToken cancellationToken)
    {
        var started = Environment.TickCount64;
        while (ModifierVirtualKeys.Any(IsKeyDown))
        {
            if (Environment.TickCount64 - started >= ModifierReleaseTimeoutMilliseconds)
            {
                break;
            }

            await Task.Delay(PollIntervalMilliseconds, cancellationToken).ConfigureAwait(true);
        }
    }

    internal static ClipboardCopyStrategy SelectClipboardCopyStrategy(string? processName)
    {
        return IsKnownTerminalProcess(processName)
            ? ClipboardCopyStrategy.Terminal
            : ClipboardCopyStrategy.Standard;
    }

    internal static bool IsKnownTerminalProcess(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName))
        {
            return false;
        }

        var normalized = processName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? processName[..^4]
            : processName;

        return normalized.Equals("WindowsTerminal", StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals("OpenConsole", StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals("conhost", StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals("cmd", StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals("powershell", StringComparison.OrdinalIgnoreCase) ||
               normalized.Equals("pwsh", StringComparison.OrdinalIgnoreCase);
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

    private static async Task<string> WaitForCopiedTextAsync(string marker, CancellationToken cancellationToken)
    {
        var started = Environment.TickCount64;
        while (Environment.TickCount64 - started < CaptureTimeoutMilliseconds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var text = await GetClipboardTextWithRetryAsync(cancellationToken).ConfigureAwait(true);
            if (!string.Equals(text, marker, StringComparison.Ordinal))
            {
                return text;
            }

            await Task.Delay(PollIntervalMilliseconds, cancellationToken).ConfigureAwait(true);
        }

        return string.Empty;
    }

    private static async Task<IDataObject?> GetClipboardDataObjectWithRetryAsync(CancellationToken cancellationToken)
    {
        return await RetryClipboardOperationAsync(() => Clipboard.GetDataObject(), cancellationToken).ConfigureAwait(true);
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

    private static async Task SetClipboardDataObjectWithRetryAsync(IDataObject dataObject, CancellationToken cancellationToken)
    {
        await RetryClipboardActionAsync(() => Clipboard.SetDataObject(dataObject, true), cancellationToken).ConfigureAwait(true);
    }

    private static async Task RestoreClipboardAfterFailureAsync(IDataObject? originalClipboard, CancellationToken cancellationToken)
    {
        if (originalClipboard is null)
        {
            return;
        }

        try
        {
            await SetClipboardDataObjectWithRetryAsync(originalClipboard, cancellationToken).ConfigureAwait(true);
        }
        catch (COMException)
        {
        }
        catch (ExternalException)
        {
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

    private static void SendCopyShortcut(ClipboardCopyStrategy copyStrategy)
    {
        if (copyStrategy == ClipboardCopyStrategy.Terminal)
        {
            SendShortcut(VirtualKey.Control, VirtualKey.Shift, VirtualKey.C);
            return;
        }

        SendShortcut(VirtualKey.Control, VirtualKey.C);
    }

    private static void SendShortcut(params ushort[] virtualKeys)
    {
        var inputs = new List<INPUT>(virtualKeys.Length * 2);
        foreach (var virtualKey in virtualKeys)
        {
            inputs.Add(KeyboardInput(virtualKey, false));
        }

        for (var index = virtualKeys.Length - 1; index >= 0; index--)
        {
            inputs.Add(KeyboardInput(virtualKeys[index], true));
        }

        var inputArray = inputs.ToArray();
        var sent = SendInput((uint)inputArray.Length, inputArray, Marshal.SizeOf<INPUT>());
        if (sent != inputArray.Length)
        {
            throw new InvalidOperationException("Не удалось отправить команду копирования.");
        }
    }

    private static bool IsKeyDown(ushort virtualKey) => (GetAsyncKeyState(virtualKey) & 0x8000) != 0;

    private static INPUT KeyboardInput(ushort key, bool keyUp)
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

    private const uint InputKeyboard = 1;
    private const uint KeyEventKeyUp = 0x0002;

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

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint numberOfInputs, INPUT[] inputs, int sizeOfInputStructure);
}

internal enum ClipboardCopyStrategy
{
    Standard,
    Terminal
}
