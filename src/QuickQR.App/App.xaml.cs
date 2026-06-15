using System.Windows;
using System.Windows.Interop;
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
    private HotkeyService? _hotkeyService;
    private TrayService? _trayService;
    private TextCaptureService? _textCaptureService;
    private readonly StartupRegistrationService _startupRegistrationService = new();
    private readonly ThemeService _themeService = new();

    public AppSettings Settings { get; private set; } = new();
    public SettingsRepository SettingsRepository { get; private set; } = null!;
    public HistoryRepository HistoryRepository { get; private set; } = null!;
    public MainViewModel MainViewModel { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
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
        if (!_hotkeyService.Register(handle, Settings.Hotkey, out var hotkeyError))
        {
            MainViewModel.StatusMessage = hotkeyError + " Выберите другую комбинацию в настройках.";
        }

        TryApplyStartupRegistration();
        _hotkeyService.HotkeyPressed += async (_, _) => await CaptureAndShowAsync().ConfigureAwait(true);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _hotkeyService?.Dispose();
        _trayService?.Dispose();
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
}
