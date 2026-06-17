using System.Collections.ObjectModel;
using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using QuickQR.App.Services;
using QuickQR.Core.Detection;
using QuickQR.Core.Generation;
using QuickQR.Core.Models;
using QuickQR.Core.Payloads;
using QuickQR.Core.Storage;
using Clipboard = System.Windows.Clipboard;

namespace QuickQR.App.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private readonly QrTypeDetector _detector;
    private readonly QrPayloadBuilder _payloadBuilder;
    private readonly QrGeneratorService _qrGenerator;
    private readonly QrReadabilityService _readabilityService;
    private readonly HistoryRepository _historyRepository;
    private readonly SensitiveDataDetector _sensitiveDataDetector;
    private readonly AppSettings _settings;
    private readonly QrTypeOption _autoOption;
    private readonly QrTypeOption _textOption;
    private QrTypeOption _selectedTypeOption;
    private string _sourceText = string.Empty;
    private string _payload = string.Empty;
    private string _payloadDraft = string.Empty;
    private string _readability = "Хорошая";
    private string _statusMessage = "Готово";
    private string _typeBadge = "Авто";
    private string _detectionReason = string.Empty;
    private BitmapSource? _qrImage;
    private bool _isExpandedView;
    private bool _isManualType;
    private bool _payloadOverridden;
    private bool _isCompactPayloadEditing;
    private bool _isQrZoomOpen;
    private bool _suppressSourceRebuild;
    private bool _suppressPayloadOverride;
    private string? _privateHistoryPayload;
    private byte[] _currentPngBytes = [];
    private CancellationTokenSource? _historyDebounce;

    public MainViewModel(
        QrTypeDetector detector,
        QrPayloadBuilder payloadBuilder,
        QrGeneratorService qrGenerator,
        QrReadabilityService readabilityService,
        HistoryRepository historyRepository,
        SensitiveDataDetector sensitiveDataDetector,
        AppSettings settings)
    {
        _detector = detector;
        _payloadBuilder = payloadBuilder;
        _qrGenerator = qrGenerator;
        _readabilityService = readabilityService;
        _historyRepository = historyRepository;
        _sensitiveDataDetector = sensitiveDataDetector;
        _settings = settings;

        TypeOptions =
        [
            new(QrPayloadType.Auto, "Авто"),
            new(QrPayloadType.Text, "Обычный текст"),
            new(QrPayloadType.Phone, "Телефон"),
            new(QrPayloadType.Email, "Email"),
            new(QrPayloadType.Url, "Ссылка"),
            new(QrPayloadType.Sms, "SMS"),
            new(QrPayloadType.Wifi, "Wi-Fi"),
            new(QrPayloadType.VCard, "Контакт"),
            new(QrPayloadType.Address, "Адрес"),
            new(QrPayloadType.Messenger, "Мессенджер"),
            new(QrPayloadType.Custom, "Пользовательский")
        ];

        _autoOption = TypeOptions.Single(option => option.Type == QrPayloadType.Auto);
        _textOption = TypeOptions.Single(option => option.Type == QrPayloadType.Text);
        _selectedTypeOption = _autoOption;

        CopySourceCommand = new RelayCommand(CopySource, () => !string.IsNullOrEmpty(SourceText));
        CopyPayloadCommand = new RelayCommand(CopyPayload, () => !string.IsNullOrEmpty(Payload));
        PasteSourceCommand = new RelayCommand(PasteSource, CanPasteText);
        PastePayloadCommand = new RelayCommand(PastePayload, CanPasteText);
        CopyPngCommand = new RelayCommand(CopyPng, () => CurrentPngBytes.Length > 0);
        SavePngCommand = new RelayCommand(SavePng, () => CurrentPngBytes.Length > 0);
        SaveSvgCommand = new RelayCommand(SaveSvg, () => !string.IsNullOrWhiteSpace(Payload));
        ReturnAutoCommand = new RelayCommand(ReturnAuto);
        UseAsTextCommand = new RelayCommand(UseSourceAsText, () => !string.IsNullOrWhiteSpace(SourceText));
        RepeatDetectionCommand = new RelayCommand(ReturnAuto, () => !string.IsNullOrWhiteSpace(SourceText));
        ApplyPayloadCommand = new RelayCommand(ApplyPayloadDraft);
        ResetPayloadCommand = new RelayCommand(ResetPayloadDraft);
        VerifyPayloadCommand = new RelayCommand(VerifyPayloadDraft);
        ToggleViewModeCommand = new RelayCommand(ToggleViewMode);
        ToggleCompactPayloadEditCommand = new RelayCommand(ToggleCompactPayloadEdit, CanToggleCompactPayloadEdit);
        SetSelectedTypeCommand = new RelayCommand(SetSelectedType);
        OpenQrZoomCommand = new RelayCommand(OpenQrZoom, () => QrImage is not null);
        CloseQrZoomCommand = new RelayCommand(CloseQrZoom);
        MarkCurrentQrPrivateCommand = new RelayCommand(MarkCurrentQrPrivate, () => !string.IsNullOrWhiteSpace(Payload));

        StatusMessage = "Введите текст или нажмите Ctrl+Shift+Q.";
        RaiseCommandStates();
    }

    public ObservableCollection<QrTypeOption> TypeOptions { get; }

    public string SourceText
    {
        get => _sourceText;
        set
        {
            if (SetProperty(ref _sourceText, value))
            {
                RaiseCommandStates();
                if (!_suppressSourceRebuild)
                {
                    RebuildFromCurrentState();
                }
            }
        }
    }

    public QrTypeOption SelectedTypeOption
    {
        get => _selectedTypeOption;
        set
        {
            if (SetProperty(ref _selectedTypeOption, value))
            {
                if (value.Type == QrPayloadType.Auto)
                {
                    ReturnAuto();
                    return;
                }

                IsManualType = true;
                PayloadOverridden = false;
                TypeBadge = "Вручную";
                StatusMessage = "Тип изменен вручную. Можно вернуть автоопределение.";
                RebuildPayload(value.Type);
            }
        }
    }

    public string Payload
    {
        get => _payload;
        set
        {
            if (SetProperty(ref _payload, value))
            {
                if (!_suppressPayloadOverride)
                {
                    PayloadOverridden = true;
                    IsManualType = true;
                    TypeBadge = "Вручную";
                    StatusMessage = "Payload изменен вручную.";
                }

                PayloadDraft = value;
                RegenerateQr();
                RaiseCommandStates();
            }
        }
    }

    public string PayloadDraft
    {
        get => _payloadDraft;
        set
        {
            if (SetProperty(ref _payloadDraft, value))
            {
                RaiseCommandStates();
            }
        }
    }

    public BitmapSource? QrImage
    {
        get => _qrImage;
        private set
        {
            if (SetProperty(ref _qrImage, value))
            {
                if (value is null)
                {
                    IsQrZoomOpen = false;
                }

                RaiseCommandStates();
            }
        }
    }

    public bool IsExpandedView
    {
        get => _isExpandedView;
        set
        {
            if (SetProperty(ref _isExpandedView, value))
            {
                OnPropertyChanged(nameof(ViewModeButtonText));
                OnPropertyChanged(nameof(ViewModeButtonGlyph));
                OnPropertyChanged(nameof(WindowWidth));
                OnPropertyChanged(nameof(WindowHeight));
                OnPropertyChanged(nameof(WindowMinWidth));
                OnPropertyChanged(nameof(WindowMinHeight));
            }
        }
    }

    public string ViewModeButtonText => IsExpandedView ? "Сократить" : "Расширить";

    public string ViewModeButtonGlyph => IsExpandedView ? "\uE73F" : "\uE740";

    public double WindowWidth => IsExpandedView ? 1180 : 500;

    public double WindowHeight => IsExpandedView ? 820 : 740;

    public double WindowMinWidth => IsExpandedView ? 1040 : 460;

    public double WindowMinHeight => IsExpandedView ? 720 : 640;

    public int QrZoomSize => Math.Clamp(_settings.QrZoomSize, 360, 900);

    public string Readability
    {
        get => _readability;
        private set => SetProperty(ref _readability, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public string TypeBadge
    {
        get => _typeBadge;
        private set => SetProperty(ref _typeBadge, value);
    }

    public string DetectionReason
    {
        get => _detectionReason;
        private set => SetProperty(ref _detectionReason, value);
    }

    public bool IsManualType
    {
        get => _isManualType;
        private set => SetProperty(ref _isManualType, value);
    }

    public bool PayloadOverridden
    {
        get => _payloadOverridden;
        private set => SetProperty(ref _payloadOverridden, value);
    }

    public bool IsCompactPayloadEditing
    {
        get => _isCompactPayloadEditing;
        private set
        {
            if (SetProperty(ref _isCompactPayloadEditing, value))
            {
                OnPropertyChanged(nameof(CompactPayloadEditGlyph));
                OnPropertyChanged(nameof(CompactPayloadTextBoxReadOnly));
                RaiseCommandStates();
            }
        }
    }

    public bool CompactPayloadTextBoxReadOnly => !IsCompactPayloadEditing;

    public string CompactPayloadEditGlyph => IsCompactPayloadEditing ? "\uE73E" : "\uE70F";

    public bool IsQrZoomOpen
    {
        get => _isQrZoomOpen;
        private set => SetProperty(ref _isQrZoomOpen, value);
    }

    public bool IsCurrentQrPrivate => !string.IsNullOrWhiteSpace(Payload) &&
                                      string.Equals(Payload, _privateHistoryPayload, StringComparison.Ordinal);

    public byte[] CurrentPngBytes
    {
        get => _currentPngBytes;
        private set
        {
            if (SetProperty(ref _currentPngBytes, value))
            {
                RaiseCommandStates();
            }
        }
    }

    public RelayCommand CopySourceCommand { get; }
    public RelayCommand CopyPayloadCommand { get; }
    public RelayCommand PasteSourceCommand { get; }
    public RelayCommand PastePayloadCommand { get; }
    public RelayCommand CopyPngCommand { get; }
    public RelayCommand SavePngCommand { get; }
    public RelayCommand SaveSvgCommand { get; }
    public RelayCommand ReturnAutoCommand { get; }
    public RelayCommand UseAsTextCommand { get; }
    public RelayCommand RepeatDetectionCommand { get; }
    public RelayCommand ApplyPayloadCommand { get; }
    public RelayCommand ResetPayloadCommand { get; }
    public RelayCommand VerifyPayloadCommand { get; }
    public RelayCommand ToggleViewModeCommand { get; }
    public RelayCommand ToggleCompactPayloadEditCommand { get; }
    public RelayCommand SetSelectedTypeCommand { get; }
    public RelayCommand OpenQrZoomCommand { get; }
    public RelayCommand CloseQrZoomCommand { get; }
    public RelayCommand MarkCurrentQrPrivateCommand { get; }

    public void ApplySourceText(string text)
    {
        _suppressSourceRebuild = true;
        SourceText = text;
        _suppressSourceRebuild = false;
        ReturnAuto();
    }

    public async Task LoadHistoryItemAsync(QrHistoryItem item)
    {
        _suppressSourceRebuild = true;
        SourceText = item.SourceText;
        _suppressSourceRebuild = false;

        IsManualType = true;
        PayloadOverridden = true;
        TypeBadge = "Вручную";
        SelectTypeWithoutRebuild(item.Type);
        SetPayloadFromBuilder(item.Payload);
        StatusMessage = "QR загружен из истории.";
        await Task.CompletedTask;
    }

    public void ApplyTemplatePayload(QrPayloadType type, string displayName, string payload)
    {
        _suppressSourceRebuild = true;
        SourceText = displayName;
        _suppressSourceRebuild = false;

        IsManualType = true;
        PayloadOverridden = true;
        TypeBadge = "Вручную";
        SelectTypeWithoutRebuild(type == QrPayloadType.Auto ? QrPayloadType.Text : type);
        SetPayloadFromBuilder(payload);
        PayloadOverridden = true;
        StatusMessage = "Payload применен из шаблона.";
    }

    public void ApplySettingsChanged()
    {
        OnPropertyChanged(nameof(QrZoomSize));

        if (IsManualType || PayloadOverridden)
        {
            RegenerateQr();
            return;
        }

        RebuildFromDetection();
    }

    private void ReturnAuto()
    {
        IsManualType = false;
        PayloadOverridden = false;
        TypeBadge = "Авто";
        RebuildFromDetection();
    }

    private void RebuildFromCurrentState()
    {
        if (IsManualType)
        {
            RebuildPayload(SelectedTypeOption.Type == QrPayloadType.Auto ? QrPayloadType.Text : SelectedTypeOption.Type);
        }
        else
        {
            RebuildFromDetection();
        }
    }

    private void RebuildFromDetection()
    {
        var result = _detector.Detect(SourceText, _settings.DefaultTypeWhenUnsure);
        DetectionReason = result.IsAmbiguous
            ? result.Reason + ". Использован тип по умолчанию."
            : result.Reason;

        var option = TypeOptions.FirstOrDefault(item => item.Type == result.Type) ?? _textOption;
        SelectTypeWithoutRebuild(option.Type);
        RebuildPayload(option.Type);
    }

    private void RebuildPayload(QrPayloadType type)
    {
        try
        {
            var payload = _payloadBuilder.Build(new QrPayloadRequest
            {
                Type = type,
                SourceText = SourceText
            });
            SetPayloadFromBuilder(payload);
            StatusMessage = string.IsNullOrWhiteSpace(SourceText)
                ? "Введите текст или нажмите Ctrl+Shift+Q."
                : "QR обновлен.";
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    private void SelectTypeWithoutRebuild(QrPayloadType type)
    {
        var option = TypeOptions.FirstOrDefault(item => item.Type == type) ?? _textOption;
        SetProperty(ref _selectedTypeOption, option, nameof(SelectedTypeOption));
    }

    private void SetPayloadFromBuilder(string payload)
    {
        _suppressPayloadOverride = true;
        Payload = payload;
        _suppressPayloadOverride = false;
    }

    private void RegenerateQr()
    {
        Readability = _readabilityService.GetReadability(Payload);

        if (string.IsNullOrWhiteSpace(Payload))
        {
            _privateHistoryPayload = null;
            OnPropertyChanged(nameof(IsCurrentQrPrivate));
            QrImage = null;
            CurrentPngBytes = [];
            return;
        }

        try
        {
            var wasPrivate = IsCurrentQrPrivate;
            if (!string.Equals(Payload, _privateHistoryPayload, StringComparison.Ordinal))
            {
                _privateHistoryPayload = null;
            }

            var bytes = _qrGenerator.GeneratePng(Payload, _settings.ErrorCorrectionLevel);
            CurrentPngBytes = bytes;
            QrImage = CreateBitmap(bytes);
            OnPropertyChanged(nameof(IsCurrentQrPrivate));

            if (wasPrivate || IsCurrentQrPrivate)
            {
                CancelPendingHistorySave();
            }
            else
            {
                ScheduleHistorySave();
            }
        }
        catch (Exception ex)
        {
            QrImage = null;
            CurrentPngBytes = [];
            StatusMessage = "Не удалось создать QR: " + ex.Message;
        }
    }

    private async Task SaveHistorySnapshotAsync()
    {
        if (!_settings.SaveHistory || string.IsNullOrWhiteSpace(Payload) || IsCurrentQrPrivate)
        {
            return;
        }

        var type = SelectedTypeOption.Type == QrPayloadType.Auto ? QrPayloadType.Text : SelectedTypeOption.Type;
        var historySource = SourceText;
        var historyPayload = Payload;
        var sensitive = _sensitiveDataDetector.IsSensitive(type, historySource, historyPayload);
        if (sensitive && _settings.DoNotSaveSensitiveData)
        {
            return;
        }

        if (type == QrPayloadType.Wifi &&
            _settings.DoNotSaveWifiPasswords &&
            TryMaskWifiPassword(historyPayload, out var maskedPayload))
        {
            historyPayload = maskedPayload;
            historySource = string.Empty;
            sensitive = true;
        }

        try
        {
            await _historyRepository.AddAsync(new QrHistoryItem
            {
                Type = type,
                DisplayName = BuildDisplayName(type, historySource),
                SourceText = historySource,
                Payload = historyPayload,
                IsSensitive = sensitive
            }, _settings.MaxHistoryItems).ConfigureAwait(false);
        }
        catch
        {
            // History persistence must not block the QR workflow.
        }
    }

    private void ScheduleHistorySave()
    {
        CancelPendingHistorySave();
        _historyDebounce = new CancellationTokenSource();
        var token = _historyDebounce.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(600, token).ConfigureAwait(false);
                await SaveHistorySnapshotAsync().ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }, token);
    }

    private void CancelPendingHistorySave()
    {
        _historyDebounce?.Cancel();
        _historyDebounce?.Dispose();
        _historyDebounce = null;
    }

    private static string BuildDisplayName(QrPayloadType type, string source)
    {
        var firstLine = source.Split(["\r\n", "\n"], StringSplitOptions.None).FirstOrDefault()?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(firstLine))
        {
            firstLine = type.ToString();
        }

        return firstLine.Length <= 80 ? firstLine : firstLine[..80] + "...";
    }

    private static bool TryMaskWifiPassword(string payload, out string maskedPayload)
    {
        maskedPayload = payload;
        const string passwordPrefix = ";P:";
        var start = payload.IndexOf(passwordPrefix, StringComparison.Ordinal);
        if (start < 0)
        {
            return false;
        }

        start += passwordPrefix.Length;
        var end = payload.IndexOf(';', start);
        if (end < 0 || end == start)
        {
            return false;
        }

        maskedPayload = payload[..start] + "******" + payload[end..];
        return true;
    }

    private static BitmapSource CreateBitmap(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private void CopySource()
    {
        Clipboard.SetText(SourceText);
        StatusMessage = "Исходный текст скопирован.";
    }

    private void CopyPayload()
    {
        Clipboard.SetText(Payload);
        StatusMessage = "Payload скопирован.";
    }

    private void PasteSource()
    {
        var text = GetClipboardText();
        if (text is null)
        {
            return;
        }

        SourceText = text;
        StatusMessage = "Исходный текст заменен из буфера обмена.";
    }

    private void PastePayload()
    {
        var text = GetClipboardText();
        if (text is null)
        {
            return;
        }

        PayloadDraft = text;
        Payload = text;
        PayloadOverridden = true;
        IsManualType = true;
        TypeBadge = "Вручную";
        StatusMessage = "Payload заменен из буфера обмена.";
    }

    private void CopyPng()
    {
        if (QrImage is null)
        {
            return;
        }

        Clipboard.SetImage(QrImage);
        StatusMessage = "PNG скопирован в буфер обмена.";
    }

    private void SavePng()
    {
        var path = ShowSaveDialog("PNG image (*.png)|*.png", "quickqr.png");
        if (path is null)
        {
            return;
        }

        TryWritePng(path, CurrentPngBytes, out var statusMessage);
        StatusMessage = statusMessage;
    }

    private void SaveSvg()
    {
        var path = ShowSaveDialog("SVG image (*.svg)|*.svg", "quickqr.svg");
        if (path is null)
        {
            return;
        }

        var svg = _qrGenerator.GenerateSvg(Payload, _settings.ErrorCorrectionLevel);
        TryWriteSvg(path, svg, out var statusMessage);
        StatusMessage = statusMessage;
    }

    internal static bool TryWritePng(string path, byte[] pngBytes, out string statusMessage)
    {
        try
        {
            File.WriteAllBytes(path, pngBytes);
            statusMessage = "PNG сохранен.";
            return true;
        }
        catch (Exception ex) when (IsExportWriteException(ex))
        {
            statusMessage = "Не удалось сохранить PNG. Проверьте доступ к папке и свободное место.";
            return false;
        }
    }

    internal static bool TryWriteSvg(string path, string svg, out string statusMessage)
    {
        try
        {
            File.WriteAllText(path, svg);
            statusMessage = "SVG сохранен.";
            return true;
        }
        catch (Exception ex) when (IsExportWriteException(ex))
        {
            statusMessage = "Не удалось сохранить SVG. Проверьте доступ к папке и свободное место.";
            return false;
        }
    }

    private static bool IsExportWriteException(Exception ex)
    {
        return ex is IOException
            or UnauthorizedAccessException
            or SecurityException
            or NotSupportedException;
    }

    private static string? ShowSaveDialog(string filter, string fileName)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = filter,
            FileName = fileName,
            AddExtension = true,
            OverwritePrompt = true
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    private void UseSourceAsText()
    {
        IsManualType = true;
        PayloadOverridden = false;
        TypeBadge = "Вручную";
        SelectTypeWithoutRebuild(QrPayloadType.Text);
        RebuildPayload(QrPayloadType.Text);
        StatusMessage = "Исходный текст используется как обычный текст.";
    }

    private void ApplyPayloadDraft()
    {
        Payload = PayloadDraft;
        PayloadOverridden = true;
        IsManualType = true;
        TypeBadge = "Вручную";
        StatusMessage = string.IsNullOrWhiteSpace(Payload)
            ? "Payload очищен."
            : "Payload применен вручную.";
    }

    private void ResetPayloadDraft()
    {
        PayloadDraft = Payload;
        StatusMessage = "Черновик payload сброшен.";
    }

    private void VerifyPayloadDraft()
    {
        StatusMessage = string.IsNullOrWhiteSpace(PayloadDraft)
            ? "Payload пустой."
            : "Payload можно использовать. Читаемость QR: " + _readabilityService.GetReadability(PayloadDraft) + ".";
    }

    private void ToggleViewMode()
    {
        IsExpandedView = !IsExpandedView;
    }

    private bool CanToggleCompactPayloadEdit()
    {
        return IsCompactPayloadEditing
            ? true
            : !string.IsNullOrWhiteSpace(Payload);
    }

    private void ToggleCompactPayloadEdit()
    {
        if (!IsCompactPayloadEditing)
        {
            PayloadDraft = Payload;
            IsCompactPayloadEditing = true;
            StatusMessage = "Редактирование payload.";
            return;
        }

        ApplyPayloadDraft();
        IsCompactPayloadEditing = false;
    }

    private void SetSelectedType(object? parameter)
    {
        if (parameter is QrTypeOption option)
        {
            SelectedTypeOption = option;
        }
    }

    private void OpenQrZoom()
    {
        if (QrImage is not null)
        {
            IsQrZoomOpen = true;
        }
    }

    private void CloseQrZoom()
    {
        IsQrZoomOpen = false;
    }

    private void MarkCurrentQrPrivate()
    {
        if (string.IsNullOrWhiteSpace(Payload))
        {
            return;
        }

        _privateHistoryPayload = Payload;
        CancelPendingHistorySave();
        OnPropertyChanged(nameof(IsCurrentQrPrivate));
        StatusMessage = "Этот QR не будет сохранен в историю.";
        RaiseCommandStates();
    }

    private void RaiseCommandStates()
    {
        CopySourceCommand.RaiseCanExecuteChanged();
        CopyPayloadCommand.RaiseCanExecuteChanged();
        PasteSourceCommand.RaiseCanExecuteChanged();
        PastePayloadCommand.RaiseCanExecuteChanged();
        CopyPngCommand.RaiseCanExecuteChanged();
        SavePngCommand.RaiseCanExecuteChanged();
        SaveSvgCommand.RaiseCanExecuteChanged();
        UseAsTextCommand.RaiseCanExecuteChanged();
        RepeatDetectionCommand.RaiseCanExecuteChanged();
        ApplyPayloadCommand.RaiseCanExecuteChanged();
        ToggleCompactPayloadEditCommand.RaiseCanExecuteChanged();
        OpenQrZoomCommand.RaiseCanExecuteChanged();
        MarkCurrentQrPrivateCommand.RaiseCanExecuteChanged();
    }

    private static bool CanPasteText()
    {
        try
        {
            return Clipboard.ContainsText();
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static string? GetClipboardText()
    {
        try
        {
            return Clipboard.ContainsText() ? Clipboard.GetText() : null;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
