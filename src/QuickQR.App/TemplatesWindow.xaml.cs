using System.Windows;
using System.Windows.Input;
using QuickQR.App.Services;
using QuickQR.App.ViewModels;
using QuickQR.Core.Payloads;

namespace QuickQR.App;

public partial class TemplatesWindow : Window
{
    private readonly MainViewModel _mainViewModel;
    private readonly TemplateConstructorViewModel _viewModel;
    private readonly ClipboardAccessService _clipboardAccess = new();

    public TemplatesWindow(MainViewModel mainViewModel)
    {
        _mainViewModel = mainViewModel;
        _viewModel = new TemplateConstructorViewModel(new QrTemplatePayloadBuilder());
        DataContext = _viewModel;
        InitializeComponent();
        Loaded += (_, _) => UpdateMaximizeGlyph();
    }

    private void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var result = _viewModel.Apply();
            _mainViewModel.ApplyTemplatePayload(result.Type, result.Template.Name, result.Payload);
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(this, ex.Message, "QuickQR", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_viewModel.PayloadPreview))
        {
            var result = await _clipboardAccess.TrySetTextAsync(_viewModel.PayloadPreview).ConfigureAwait(true);
            _viewModel.SetClipboardStatus(result);
        }
    }

    private void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.ResetFields();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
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
        if (TemplatesMaximizeGlyph is not null)
        {
            TemplatesMaximizeGlyph.Text = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
        }
    }
}
