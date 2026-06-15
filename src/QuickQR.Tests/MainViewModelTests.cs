using QuickQR.App.Services;
using QuickQR.App.ViewModels;
using QuickQR.Core.Detection;
using QuickQR.Core.Generation;
using QuickQR.Core.Models;
using QuickQR.Core.Payloads;
using QuickQR.Core.Storage;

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

    private static MainViewModel CreateViewModel()
    {
        var settings = new AppSettings
        {
            SaveHistory = false
        };

        return new MainViewModel(
            new QrTypeDetector(),
            new QrPayloadBuilder(),
            new QrGeneratorService(),
            new QrReadabilityService(),
            new HistoryRepository(
                new JsonStorageService(),
                new AppDataPaths(Path.Combine(Path.GetTempPath(), "QuickQR.Tests", Guid.NewGuid().ToString("N")))),
            new SensitiveDataDetector(),
            settings);
    }
}
