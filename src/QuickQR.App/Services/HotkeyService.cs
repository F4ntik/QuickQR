using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace QuickQR.App.Services;

public sealed class HotkeyService : IDisposable
{
    private const int HotkeyId = 0x5152;
    private const int WmHotkey = 0x0312;
    private const uint ModNoRepeat = 0x4000;
    private const int ErrorAccessDenied = 5;
    private const int ErrorInvalidWindowHandle = 1400;
    private const int ErrorHotkeyAlreadyRegistered = 1409;

    private HwndSource? _source;
    private IntPtr _handle;
    private bool _registered;

    public event EventHandler? HotkeyPressed;

    public string? RegisteredHotkey { get; private set; }
    public uint? RegisteredVirtualKey { get; private set; }

    public bool Register(IntPtr windowHandle, string hotkey, out string? error)
    {
        error = null;
        if (!HotkeyGesture.TryParse(hotkey, out var gesture, out error) || gesture is null)
        {
            return false;
        }

        _handle = windowHandle;
        EnsureHook(windowHandle);
        UnregisterCurrent();

        _registered = RegisterHotKey(windowHandle, HotkeyId, gesture.Modifiers | ModNoRepeat, gesture.VirtualKey);
        RegisteredHotkey = _registered ? gesture.DisplayText : null;
        RegisteredVirtualKey = _registered ? gesture.VirtualKey : null;
        if (!_registered)
        {
            error = MapRegistrationError(Marshal.GetLastWin32Error());
        }

        return _registered;
    }

    internal static string MapRegistrationError(int errorCode)
    {
        return errorCode switch
        {
            ErrorHotkeyAlreadyRegistered => "Горячая клавиша уже занята другим приложением.",
            ErrorInvalidWindowHandle => "Не удалось зарегистрировать горячую клавишу: окно приложения еще не готово.",
            ErrorAccessDenied => "Не удалось зарегистрировать горячую клавишу: Windows отказала в доступе.",
            0 => "Не удалось зарегистрировать горячую клавишу.",
            _ => $"Не удалось зарегистрировать горячую клавишу. Код Win32: {errorCode}."
        };
    }

    public void Dispose()
    {
        UnregisterCurrent();

        _source?.RemoveHook(WndProc);
        _source = null;
    }

    private void EnsureHook(IntPtr windowHandle)
    {
        if (_source is not null)
        {
            return;
        }

        _source = HwndSource.FromHwnd(windowHandle);
        _source?.AddHook(WndProc);
    }

    private void UnregisterCurrent()
    {
        if (!_registered)
        {
            return;
        }

        UnregisterHotKey(_handle, HotkeyId);
        _registered = false;
        RegisteredHotkey = null;
        RegisteredVirtualKey = null;
    }

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            HotkeyPressed?.Invoke(this, EventArgs.Empty);
        }

        return IntPtr.Zero;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
