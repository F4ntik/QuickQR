using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace QuickQR.App.Services;

public sealed class HotkeyService : IDisposable
{
    private const int HotkeyId = 0x5152;
    private const int WmHotkey = 0x0312;
    private const uint ModNoRepeat = 0x4000;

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
            error = "Горячая клавиша занята другим приложением.";
        }

        return _registered;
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
