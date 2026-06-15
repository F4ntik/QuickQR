using System.Windows.Input;
using System.Windows.Interop;

namespace QuickQR.App.Services;

public sealed record HotkeyGesture(string DisplayText, uint Modifiers, uint VirtualKey)
{
    public const uint ModAlt = 0x0001;
    public const uint ModControl = 0x0002;
    public const uint ModShift = 0x0004;
    public const uint ModWin = 0x0008;

    private static readonly HashSet<Key> ModifierOnlyKeys =
    [
        Key.LeftCtrl,
        Key.RightCtrl,
        Key.LeftShift,
        Key.RightShift,
        Key.LeftAlt,
        Key.RightAlt,
        Key.LWin,
        Key.RWin,
        Key.System,
        Key.ImeProcessed,
        Key.None
    ];

    public static bool TryParse(string? value, out HotkeyGesture? gesture, out string? error)
    {
        gesture = null;
        error = null;

        if (string.IsNullOrWhiteSpace(value))
        {
            error = "Укажите горячую клавишу.";
            return false;
        }

        var parts = value.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
        {
            error = "Комбинация должна содержать модификатор и клавишу.";
            return false;
        }

        var modifiers = ModifierKeys.None;
        Key? key = null;

        foreach (var part in parts)
        {
            if (IsControl(part))
            {
                modifiers |= ModifierKeys.Control;
            }
            else if (part.Equals("Shift", StringComparison.OrdinalIgnoreCase))
            {
                modifiers |= ModifierKeys.Shift;
            }
            else if (part.Equals("Alt", StringComparison.OrdinalIgnoreCase))
            {
                modifiers |= ModifierKeys.Alt;
            }
            else if (part.Equals("Win", StringComparison.OrdinalIgnoreCase) ||
                     part.Equals("Windows", StringComparison.OrdinalIgnoreCase))
            {
                modifiers |= ModifierKeys.Windows;
            }
            else if (key is null && TryParseKey(part, out var parsedKey))
            {
                key = parsedKey;
            }
            else
            {
                error = "Не удалось распознать комбинацию.";
                return false;
            }
        }

        return TryCreate(key ?? Key.None, modifiers, out gesture, out error);
    }

    public static bool TryFromKeyEvent(Key eventKey, ModifierKeys modifiers, out HotkeyGesture? gesture, out string? error)
    {
        var key = eventKey == Key.System || eventKey == Key.ImeProcessed
            ? Keyboard.PrimaryDevice.ActiveSource is null ? eventKey : KeyInterop.KeyFromVirtualKey(KeyInterop.VirtualKeyFromKey(eventKey))
            : eventKey;

        return TryCreate(key, modifiers, out gesture, out error);
    }

    private static bool TryCreate(Key key, ModifierKeys modifiers, out HotkeyGesture? gesture, out string? error)
    {
        gesture = null;
        error = null;

        if (ModifierOnlyKeys.Contains(key))
        {
            error = "Нажмите обычную клавишу вместе с Ctrl, Alt, Shift или Win.";
            return false;
        }

        if ((modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) == 0)
        {
            error = "Добавьте Ctrl, Alt или Win, чтобы комбинация не мешала вводу текста.";
            return false;
        }

        var virtualKey = (uint)KeyInterop.VirtualKeyFromKey(key);
        if (virtualKey == 0)
        {
            error = "Эта клавиша не поддерживается для глобальной комбинации.";
            return false;
        }

        var nativeModifiers = ToNativeModifiers(modifiers);
        var display = BuildDisplayText(modifiers, key);
        gesture = new HotkeyGesture(display, nativeModifiers, virtualKey);
        return true;
    }

    private static bool TryParseKey(string value, out Key key)
    {
        key = Key.None;

        if (value.Length == 1)
        {
            var character = char.ToUpperInvariant(value[0]);
            if (character is >= 'A' and <= 'Z')
            {
                key = KeyInterop.KeyFromVirtualKey(character);
                return true;
            }

            if (character is >= '0' and <= '9')
            {
                key = KeyInterop.KeyFromVirtualKey(character);
                return true;
            }
        }

        try
        {
            var converter = new KeyConverter();
            if (converter.ConvertFromInvariantString(value) is Key converted && converted != Key.None)
            {
                key = converted;
                return true;
            }
        }
        catch (NotSupportedException)
        {
        }

        return false;
    }

    private static uint ToNativeModifiers(ModifierKeys modifiers)
    {
        uint result = 0;
        if (modifiers.HasFlag(ModifierKeys.Alt))
        {
            result |= ModAlt;
        }

        if (modifiers.HasFlag(ModifierKeys.Control))
        {
            result |= ModControl;
        }

        if (modifiers.HasFlag(ModifierKeys.Shift))
        {
            result |= ModShift;
        }

        if (modifiers.HasFlag(ModifierKeys.Windows))
        {
            result |= ModWin;
        }

        return result;
    }

    private static string BuildDisplayText(ModifierKeys modifiers, Key key)
    {
        var parts = new List<string>();
        if (modifiers.HasFlag(ModifierKeys.Control))
        {
            parts.Add("Ctrl");
        }

        if (modifiers.HasFlag(ModifierKeys.Alt))
        {
            parts.Add("Alt");
        }

        if (modifiers.HasFlag(ModifierKeys.Shift))
        {
            parts.Add("Shift");
        }

        if (modifiers.HasFlag(ModifierKeys.Windows))
        {
            parts.Add("Win");
        }

        parts.Add(GetDisplayKey(key));
        return string.Join("+", parts);
    }

    private static string GetDisplayKey(Key key)
    {
        if (key is >= Key.A and <= Key.Z)
        {
            return key.ToString();
        }

        if (key is >= Key.D0 and <= Key.D9)
        {
            return ((int)(key - Key.D0)).ToString();
        }

        if (key is >= Key.NumPad0 and <= Key.NumPad9)
        {
            return "Num " + (int)(key - Key.NumPad0);
        }

        return key.ToString();
    }

    private static bool IsControl(string value)
    {
        return value.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) ||
               value.Equals("Control", StringComparison.OrdinalIgnoreCase);
    }
}
