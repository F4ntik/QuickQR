using QuickQR.App.Services;
using QuickQR.App.ViewModels;
using QuickQR.Core.Detection;
using QuickQR.Core.Generation;
using QuickQR.Core.Models;
using QuickQR.Core.Payloads;
using QuickQR.Core.Storage;
using System.Windows;

namespace QuickQR.Tests;

public sealed class MainViewModelTests
{
    [Fact]
    public void Compact_payload_edit_command_applies_draft_and_returns_to_readonly()
    {
        var viewModel = CreateViewModel();
        viewModel.ApplySourceText("hello");

        viewModel.ToggleCompactPayloadEditCommand.Execute(null);
        viewModel.PayloadDraft = "edited payload";
        viewModel.ToggleCompactPayloadEditCommand.Execute(null);

        Assert.False(viewModel.IsCompactPayloadEditing);
        Assert.Equal("edited payload", viewModel.Payload);
        Assert.Equal("\uE70F", viewModel.CompactPayloadEditGlyph);
        Assert.NotNull(viewModel.QrImage);
    }

    [Fact]
    public void Compact_payload_edit_command_switches_to_accept_glyph_while_editing()
    {
        var viewModel = CreateViewModel();
        viewModel.ApplySourceText("hello");

        viewModel.ToggleCompactPayloadEditCommand.Execute(null);

        Assert.True(viewModel.IsCompactPayloadEditing);
        Assert.Equal("hello", viewModel.PayloadDraft);
        Assert.Equal("\uE73E", viewModel.CompactPayloadEditGlyph);
    }

    [Fact]
    public void Compact_payload_edit_command_allows_empty_draft()
    {
        var viewModel = CreateViewModel();
        viewModel.ApplySourceText("hello");

        viewModel.ToggleCompactPayloadEditCommand.Execute(null);
        viewModel.PayloadDraft = string.Empty;

        Assert.True(viewModel.ToggleCompactPayloadEditCommand.CanExecute(null));

        viewModel.ToggleCompactPayloadEditCommand.Execute(null);

        Assert.False(viewModel.IsCompactPayloadEditing);
        Assert.Equal(string.Empty, viewModel.Payload);
        Assert.Null(viewModel.QrImage);
        Assert.Equal("Payload очищен.", viewModel.StatusMessage);
    }

    [Fact]
    public void Toggle_view_mode_updates_window_dimensions_both_directions()
    {
        var viewModel = CreateViewModel();

        Assert.False(viewModel.IsExpandedView);
        Assert.Equal(500, viewModel.WindowWidth);
        Assert.Equal(740, viewModel.WindowHeight);
        Assert.Equal(460, viewModel.WindowMinWidth);

        viewModel.ToggleViewModeCommand.Execute(null);

        Assert.True(viewModel.IsExpandedView);
        Assert.Equal(1180, viewModel.WindowWidth);
        Assert.Equal(820, viewModel.WindowHeight);
        Assert.Equal(1040, viewModel.WindowMinWidth);

        viewModel.ToggleViewModeCommand.Execute(null);

        Assert.False(viewModel.IsExpandedView);
        Assert.Equal(500, viewModel.WindowWidth);
        Assert.Equal(740, viewModel.WindowHeight);
        Assert.Equal(460, viewModel.WindowMinWidth);
    }

    [Fact]
    public void ApplyTemplatePayload_sets_manual_payload_type_and_regenerates_qr()
    {
        var viewModel = CreateViewModel();

        viewModel.ApplyTemplatePayload(
            QrPayloadType.Messenger,
            "WhatsApp",
            "https://wa.me/31612345678?text=Hello%20World");

        Assert.True(viewModel.IsManualType);
        Assert.True(viewModel.PayloadOverridden);
        Assert.Equal("Вручную", viewModel.TypeBadge);
        Assert.Equal(QrPayloadType.Messenger, viewModel.SelectedTypeOption.Type);
        Assert.Equal("WhatsApp", viewModel.SourceText);
        Assert.Equal("https://wa.me/31612345678?text=Hello%20World", viewModel.Payload);
        Assert.NotNull(viewModel.QrImage);
        Assert.Equal("Payload применен из шаблона.", viewModel.StatusMessage);
    }

    [Fact]
    public void Paste_source_command_replaces_source_text_and_regenerates_qr()
    {
        RunOnStaThread(() =>
        {
            var viewModel = CreateViewModel();
            viewModel.ApplySourceText("old");
            Clipboard.SetText("https://example.com/new");

            var command = Assert.IsType<RelayCommand>(
                typeof(MainViewModel).GetProperty("PasteSourceCommand")?.GetValue(viewModel));

            command.Execute(null);

            Assert.Equal("https://example.com/new", viewModel.SourceText);
            Assert.Equal("https://example.com/new", viewModel.Payload);
            Assert.NotNull(viewModel.QrImage);
        });
    }

    [Fact]
    public void Paste_payload_command_replaces_payload_and_marks_manual_override()
    {
        RunOnStaThread(() =>
        {
            var viewModel = CreateViewModel();
            viewModel.ApplySourceText("old");
            Clipboard.SetText("manual payload");

            var command = Assert.IsType<RelayCommand>(
                typeof(MainViewModel).GetProperty("PastePayloadCommand")?.GetValue(viewModel));

            command.Execute(null);

            Assert.Equal("manual payload", viewModel.Payload);
            Assert.Equal("manual payload", viewModel.PayloadDraft);
            Assert.True(viewModel.IsManualType);
            Assert.True(viewModel.PayloadOverridden);
            Assert.Equal("Вручную", viewModel.TypeBadge);
            Assert.NotNull(viewModel.QrImage);
        });
    }

    [Fact]
    public async Task Mark_current_qr_private_skips_only_current_history_save()
    {
        var paths = new AppDataPaths(Path.Combine(Path.GetTempPath(), "QuickQR.Tests", Guid.NewGuid().ToString("N")));
        var repository = new HistoryRepository(new JsonStorageService(), paths);
        var viewModel = CreateViewModel(
            new AppSettings
            {
                SaveHistory = true,
                MaxHistoryItems = 10
            },
            repository);

        viewModel.ApplySourceText("private note");
        viewModel.MarkCurrentQrPrivateCommand.Execute(null);
        await Task.Delay(700);

        var history = await repository.LoadAsync();
        Assert.Empty(history);
        Assert.True(viewModel.IsCurrentQrPrivate);
        Assert.Equal("Этот QR не будет сохранен в историю.", viewModel.StatusMessage);

        viewModel.ApplySourceText("public note");
        await Task.Delay(700);

        history = await repository.LoadAsync();
        var item = Assert.Single(history);
        Assert.Equal("public note", item.Payload);
        Assert.False(viewModel.IsCurrentQrPrivate);
    }

    [Fact]
    public void Clearing_payload_resets_current_private_marker()
    {
        var viewModel = CreateViewModel();

        viewModel.ApplySourceText("private note");
        viewModel.MarkCurrentQrPrivateCommand.Execute(null);

        Assert.True(viewModel.IsCurrentQrPrivate);

        viewModel.Payload = string.Empty;

        Assert.False(viewModel.IsCurrentQrPrivate);

        viewModel.Payload = "private note";

        Assert.False(viewModel.IsCurrentQrPrivate);
    }

    [Fact]
    public void Mark_current_qr_private_command_requires_payload()
    {
        var viewModel = CreateViewModel();

        Assert.False(viewModel.MarkCurrentQrPrivateCommand.CanExecute(null));

        viewModel.ApplySourceText("hello");

        Assert.True(viewModel.MarkCurrentQrPrivateCommand.CanExecute(null));
    }

    private static MainViewModel CreateViewModel(AppSettings? settings = null, HistoryRepository? historyRepository = null)
    {
        settings ??= new AppSettings
        {
            SaveHistory = false
        };

        return new MainViewModel(
            new QrTypeDetector(),
            new QrPayloadBuilder(),
            new QrGeneratorService(),
            new QrReadabilityService(),
            historyRepository ?? new HistoryRepository(
                new JsonStorageService(),
                new AppDataPaths(Path.Combine(Path.GetTempPath(), "QuickQR.Tests", Guid.NewGuid().ToString("N")))),
            new SensitiveDataDetector(),
            settings);
    }

    private static void RunOnStaThread(Action action)
    {
        Exception? exception = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                exception = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (exception is not null)
        {
            throw exception;
        }
    }
}
