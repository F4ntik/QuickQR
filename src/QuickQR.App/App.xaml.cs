using System.Windows;
using System.Windows.Interop;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using QuickQR.App.Services;
using QuickQR.App.ViewModels;
using QuickQR.Core.Detection;
using QuickQR.Core.Generation;
using QuickQR.Core.Models;
using QuickQR.Core.Payloads;
using QuickQR.Core.Storage;

namespace QuickQR.App;

public partial class App : System.Windows.Application
{
    private const string SingleInstanceMutexName = @"Local\QuickQR.SingleInstance";
    private const string SingleInstanceWakeMessageName = "QuickQR.ShowExistingInstance";
    private static readonly IntPtr HwndBroadcast = new(0xffff);

    private HotkeyService? _hotkeyService;
    private TrayService? _trayService;
    private TextCaptureService? _textCaptureService;
    private readonly StartupRegistrationService _startupRegistrationService = new();
    private readonly ThemeService _themeService = new();
    private Mutex? _singleInstanceMutex;
    private int _singleInstanceWakeMessage;
    private HwndSource? _mainWindowSource;

    public AppSettings Settings { get; private set; } = new();
    public SettingsRepository SettingsRepository { get; private set; } = null!;
    public HistoryRepository HistoryRepository { get; private set; } = null!;
    public MainViewModel MainViewModel { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        if (!TryAcquireSingleInstance())
        {
            NotifyExistingInstance();
            Shutdown();
            return;
        }

        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var paths = new AppDataPaths();
        var storage = new JsonStorageService();
        SettingsRepository = new SettingsRepository(storage, paths);
        HistoryRepository = new HistoryRepository(storage, paths);
        Settings = SettingsRepository.LoadAsync().GetAwaiter().GetResult();
        _themeService.Apply(Settings.Theme);

        MainViewModel = new MainViewModel(
            new QrTypeDetector(),
            new QrPayloadBuilder(),
            new QrGeneratorService(),
            new QrReadabilityService(),
            HistoryRepository,
            new SensitiveDataDetector(),
            Settings);

        _textCaptureService = new TextCaptureService();
        _hotkeyService = new HotkeyService();

        var mainWindow = new MainWindow(MainViewModel)
        {
            Topmost = Settings.AlwaysOnTop
        };
        MainWindow = mainWindow;

        _trayService = new TrayService(mainWindow);
        mainWindow.Show();

        var handle = new WindowInteropHelper(mainWindow).Handle;
        _singleInstanceWakeMessage = RegisterWindowMessage(SingleInstanceWakeMessageName);
        _mainWindowSource = HwndSource.FromHwnd(handle);
        _mainWindowSource?.AddHook(WndProc);

        if (!_hotkeyService.Register(handle, Settings.Hotkey, out var hotkeyError))
        {
            MainViewModel.StatusMessage = hotkeyError + " Выберите другую комбинацию в настройках.";
        }

        TryApplyStartupRegistration();
        _hotkeyService.HotkeyPressed += async (_, _) => await CaptureAndShowAsync().ConfigureAwait(true);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        DisposeTrayIcon();
        _mainWindowSource?.RemoveHook(WndProc);
        _mainWindowSource = null;
        _hotkeyService?.Dispose();
        ReleaseSingleInstance();
        base.OnExit(e);
    }

    public async Task SaveSettingsAsync()
    {
        await SettingsRepository.SaveAsync(Settings).ConfigureAwait(false);
    }

    public AppSettings CloneSettings()
    {
        return new AppSettings
        {
            Hotkey = Settings.Hotkey,
            StartWithWindows = Settings.StartWithWindows,
            AlwaysOnTop = Settings.AlwaysOnTop,
            RestoreClipboardAfterCapture = Settings.RestoreClipboardAfterCapture,
            SaveHistory = Settings.SaveHistory,
            MaxHistoryItems = Settings.MaxHistoryItems,
            DoNotSaveSensitiveData = Settings.DoNotSaveSensitiveData,
            DoNotSaveWifiPasswords = Settings.DoNotSaveWifiPasswords,
            Theme = Settings.Theme,
            Language = Settings.Language,
            ErrorCorrectionLevel = Settings.ErrorCorrectionLevel,
            QrZoomSize = Settings.QrZoomSize,
            DefaultTypeWhenUnsure = Settings.DefaultTypeWhenUnsure
        };
    }

    public async Task<string> ApplyAndSaveSettingsAsync(AppSettings previousSettings)
    {
        ArgumentNullException.ThrowIfNull(previousSettings);

        _themeService.Apply(Settings.Theme);
        ApplyMainWindowSettings();
        TryApplyStartupRegistration();

        if (!string.Equals(Settings.Hotkey, previousSettings.Hotkey, StringComparison.Ordinal))
        {
            if (!TryRegisterHotkey(Settings.Hotkey, out var hotkeyError))
            {
                CopySettings(previousSettings, Settings);
                _themeService.Apply(Settings.Theme);
                ApplyMainWindowSettings();
                TryApplyStartupRegistration();
                TryRegisterHotkey(Settings.Hotkey, out _);
                MainViewModel.ApplySettingsChanged();
                await SaveSettingsAsync().ConfigureAwait(true);
                return hotkeyError + " Оставлена прежняя комбинация.";
            }
        }

        MainViewModel.ApplySettingsChanged();
        await SaveSettingsAsync().ConfigureAwait(true);
        return "Настройки сохранены.";
    }

    private bool TryRegisterHotkey(string hotkey, out string message)
    {
        message = string.Empty;
        if (_hotkeyService is null || MainWindow is null)
        {
            return true;
        }

        var handle = new WindowInteropHelper(MainWindow).Handle;
        if (_hotkeyService.Register(handle, hotkey, out var error))
        {
            Settings.Hotkey = _hotkeyService.RegisteredHotkey ?? hotkey;
            return true;
        }

        message = error ?? "Не удалось зарегистрировать горячую клавишу.";
        return false;
    }

    private void ApplyMainWindowSettings()
    {
        if (MainWindow is not null)
        {
            MainWindow.Topmost = Settings.AlwaysOnTop;
        }
    }

    private void DisposeTrayIcon()
    {
        _trayService?.Dispose();
        _trayService = null;
    }

    private void TryApplyStartupRegistration()
    {
        try
        {
            _startupRegistrationService.SetEnabled(Settings.StartWithWindows);
        }
        catch (Exception ex)
        {
            MainViewModel.StatusMessage = "Не удалось обновить автозапуск: " + ex.Message;
        }
    }

    private static void CopySettings(AppSettings source, AppSettings target)
    {
        target.Hotkey = source.Hotkey;
        target.StartWithWindows = source.StartWithWindows;
        target.AlwaysOnTop = source.AlwaysOnTop;
        target.RestoreClipboardAfterCapture = source.RestoreClipboardAfterCapture;
        target.SaveHistory = source.SaveHistory;
        target.MaxHistoryItems = source.MaxHistoryItems;
        target.DoNotSaveSensitiveData = source.DoNotSaveSensitiveData;
        target.DoNotSaveWifiPasswords = source.DoNotSaveWifiPasswords;
        target.Theme = source.Theme;
        target.Language = source.Language;
        target.ErrorCorrectionLevel = source.ErrorCorrectionLevel;
        target.QrZoomSize = source.QrZoomSize;
        target.DefaultTypeWhenUnsure = source.DefaultTypeWhenUnsure;
    }

    private async Task CaptureAndShowAsync()
    {
        if (_textCaptureService is null || MainWindow is null)
        {
            return;
        }

        try
        {
            var triggerVirtualKey = _hotkeyService?.RegisteredVirtualKey is { } registeredVirtualKey
                ? (ushort?)registeredVirtualKey
                : null;
            var result = await _textCaptureService.CaptureSelectedTextAsync(
                Settings.RestoreClipboardAfterCapture,
                triggerVirtualKey,
                CancellationToken.None).ConfigureAwait(true);
            if (!result.HasText)
            {
                MainViewModel.StatusMessage = result.StatusMessage;
                ShowMainWindow();
                return;
            }

            MainViewModel.ApplySourceText(result.Text);
            MainViewModel.StatusMessage = result.StatusMessage;
            ShowMainWindow();
        }
        catch (Exception ex)
        {
            MainViewModel.StatusMessage = ex.Message;
            ShowMainWindow();
        }
    }

    private void ShowMainWindow()
    {
        if (MainWindow is null)
        {
            return;
        }

        if (MainWindow.WindowState == WindowState.Minimized)
        {
            MainWindow.WindowState = WindowState.Normal;
        }

        MainWindow.ShowInTaskbar = true;
        if (!MainWindow.IsVisible)
        {
            MainWindow.Show();
        }

        MainWindow.Activate();
    }

    private bool TryAcquireSingleInstance()
    {
        _singleInstanceMutex = new Mutex(true, SingleInstanceMutexName, out var createdNew);
        if (createdNew)
        {
            return true;
        }

        _singleInstanceMutex.Dispose();
        _singleInstanceMutex = null;
        return false;
    }

    private void ReleaseSingleInstance()
    {
        if (_singleInstanceMutex is null)
        {
            return;
        }

        try
        {
            _singleInstanceMutex.ReleaseMutex();
        }
        catch (ApplicationException)
        {
        }

        _singleInstanceMutex.Dispose();
        _singleInstanceMutex = null;
    }

    private void NotifyExistingInstance()
    {
        var message = RegisterWindowMessage(SingleInstanceWakeMessageName);
        if (message != 0)
        {
            PostMessage(HwndBroadcast, message, UIntPtr.Zero, IntPtr.Zero);
        }

        TryActivateExistingProcessWindow();
    }

    private static void TryActivateExistingProcessWindow()
    {
        try
        {
            using var currentProcess = Process.GetCurrentProcess();
            foreach (var process in Process.GetProcessesByName(currentProcess.ProcessName))
            {
                using (process)
                {
                    if (process.Id == currentProcess.Id || process.MainWindowHandle == IntPtr.Zero)
                    {
                        continue;
                    }

                    ShowWindow(process.MainWindowHandle, ShowWindowRestore);
                    SetForegroundWindow(process.MainWindowHandle);
                    return;
                }
            }
        }
        catch (InvalidOperationException)
        {
        }
        catch (System.ComponentModel.Win32Exception)
        {
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (_singleInstanceWakeMessage != 0 && message == _singleInstanceWakeMessage)
        {
            ShowMainWindow();
            handled = true;
        }

        return IntPtr.Zero;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int RegisterWindowMessage(string message);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessage(IntPtr hwnd, int message, UIntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hwnd, int commandShow);

    private const int ShowWindowRestore = 9;
}
