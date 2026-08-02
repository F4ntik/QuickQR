using System.Windows;
using System.IO;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using QuickQR.App.Services;
using QuickQR.Core.Models;
using QuickQR.Core.Storage;

namespace QuickQR.App;

public partial class SettingsWindow : Window
{
    private const int MinHistoryItems = 1;
    private const int MaxHistoryItems = 5000;
    private const int MinQrZoomSize = 360;
    private const int MaxQrZoomSize = 900;

    private readonly AppSettings _settings;
    private readonly AppSettings _draft;
    private readonly HistoryRepository _historyRepository;

    public SettingsWindow(AppSettings settings, HistoryRepository historyRepository)
    {
        _settings = settings;
        _historyRepository = historyRepository;
        _draft = CloneSettings(settings);

        InitializeComponent();
        DataContext = _draft;
    }

    public IReadOnlyList<OptionItem> ThemeOptions { get; } =
    [
        new("Как в Windows", "System"),
        new("Светлая", "Light"),
        new("Темная", "Dark")
    ];

    public IReadOnlyList<OptionItem> LanguageOptions { get; } =
    [
        new("Русский", "ru-RU")
    ];

    public IReadOnlyList<OptionItem> ErrorCorrectionOptions { get; } =
    [
        new("M - стандартный", "M"),
        new("L - компактный QR", "L"),
        new("Q - выше надежность", "Q"),
        new("H - максимум надежности", "H")
    ];

    public IReadOnlyList<TypeOptionItem> DefaultTypeOptions { get; } =
    [
        new("Обычный текст", QrPayloadType.Text),
        new("Телефон", QrPayloadType.Phone),
        new("Email", QrPayloadType.Email),
        new("Ссылка", QrPayloadType.Url)
    ];

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        BindingOperations.GetBindingExpression(MaxHistoryItemsTextBox, System.Windows.Controls.TextBox.TextProperty)?.UpdateSource();
        BindingOperations.GetBindingExpression(QrZoomSizeTextBox, System.Windows.Controls.TextBox.TextProperty)?.UpdateSource();
        if (Validation.GetHasError(MaxHistoryItemsTextBox))
        {
            ShowValidation("Максимум записей истории должен быть числом.");
            return;
        }

        if (Validation.GetHasError(QrZoomSizeTextBox))
        {
            ShowValidation("Размер увеличенного QR должен быть числом.");
            return;
        }

        if (_draft.MaxHistoryItems is < MinHistoryItems or > MaxHistoryItems)
        {
            ShowValidation($"Максимум записей истории должен быть от {MinHistoryItems} до {MaxHistoryItems}.");
            return;
        }

        if (_draft.QrZoomSize is < MinQrZoomSize or > MaxQrZoomSize)
        {
            ShowValidation($"Размер увеличенного QR должен быть от {MinQrZoomSize} до {MaxQrZoomSize} px.");
            return;
        }

        if (!HotkeyGesture.TryParse(_draft.Hotkey, out var hotkey, out var hotkeyError) || hotkey is null)
        {
            ShowValidation(hotkeyError ?? "Проверьте горячую клавишу.");
            return;
        }

        _draft.Hotkey = hotkey.DisplayText;
        _draft.Theme = NormalizeValue(_draft.Theme, "System", ThemeOptions);
        _draft.Language = NormalizeValue(_draft.Language, "ru-RU", LanguageOptions);
        _draft.ErrorCorrectionLevel = NormalizeValue(_draft.ErrorCorrectionLevel, "M", ErrorCorrectionOptions);

        CopySettings(_draft, _settings);
        DialogResult = true;
        Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void MaximizeButton_Click(object sender, RoutedEventArgs e)
    {
        ToggleMaximize();
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            ToggleMaximize();
            return;
        }

        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void Window_StateChanged(object sender, EventArgs e)
    {
        UpdateMaximizeGlyph();
    }

    private void ToggleMaximize()
    {
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    private void UpdateMaximizeGlyph()
    {
        if (SettingsMaximizeGlyph is not null)
        {
            SettingsMaximizeGlyph.Text = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
        }
    }

    private void HotkeyTextBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        e.Handled = true;

        var key = e.Key switch
        {
            Key.System => e.SystemKey,
            Key.ImeProcessed => e.ImeProcessedKey,
            _ => e.Key
        };

        if (HotkeyGesture.TryFromKeyEvent(key, Keyboard.Modifiers, out var hotkey, out var error) && hotkey is not null)
        {
            _draft.Hotkey = hotkey.DisplayText;
            HotkeyTextBox.Text = hotkey.DisplayText;
            StatusText.Text = "Новая комбинация будет проверена при сохранении.";
            return;
        }

        StatusText.Text = error ?? "Нажмите комбинацию с Ctrl, Alt или Win.";
    }

    private void ResetHotkeyButton_Click(object sender, RoutedEventArgs e)
    {
        _draft.Hotkey = "Ctrl+Shift+Q";
        HotkeyTextBox.Text = _draft.Hotkey;
        StatusText.Text = "Возвращена комбинация по умолчанию.";
    }

    private async void ClearHistoryButton_Click(object sender, RoutedEventArgs e)
    {
        if (System.Windows.MessageBox.Show(this, "Очистить всю историю QR?", "QuickQR", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        await ClearHistoryAsync().ConfigureAwait(true);
    }

    private async Task ClearHistoryAsync()
    {
        try
        {
            await _historyRepository.ClearAsync().ConfigureAwait(true);
            StatusText.Text = "История очищена.";
        }
        catch (IOException ex)
        {
            StatusText.Text = "Не удалось очистить историю: " + ex.Message;
        }
        catch (UnauthorizedAccessException ex)
        {
            StatusText.Text = "Не удалось очистить историю: " + ex.Message;
        }
    }

    private void ShowValidation(string message)
    {
        StatusText.Text = message;
        System.Windows.MessageBox.Show(this, message, "QuickQR", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private static string NormalizeValue(string? value, string fallback, IEnumerable<OptionItem> options)
    {
        return options.Any(option => string.Equals(option.Value, value, StringComparison.OrdinalIgnoreCase))
            ? value ?? fallback
            : fallback;
    }

    private static AppSettings CloneSettings(AppSettings settings)
    {
        return new AppSettings
        {
            Hotkey = settings.Hotkey,
            StartWithWindows = settings.StartWithWindows,
            AlwaysOnTop = settings.AlwaysOnTop,
            RestoreClipboardAfterCapture = settings.RestoreClipboardAfterCapture,
            SaveHistory = settings.SaveHistory,
            MaxHistoryItems = settings.MaxHistoryItems,
            DoNotSaveSensitiveData = settings.DoNotSaveSensitiveData,
            DoNotSaveWifiPasswords = settings.DoNotSaveWifiPasswords,
            Theme = settings.Theme,
            Language = settings.Language,
            ErrorCorrectionLevel = settings.ErrorCorrectionLevel,
            QrZoomSize = settings.QrZoomSize,
            DefaultTypeWhenUnsure = settings.DefaultTypeWhenUnsure
        };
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
}

public sealed record OptionItem(string Label, string Value);

public sealed record TypeOptionItem(string Label, QrPayloadType Value);
