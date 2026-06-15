using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using QuickQR.App.ViewModels;
using WpfButton = System.Windows.Controls.Button;

namespace QuickQR.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = _viewModel;
        InitializeComponent();
        Loaded += (_, _) =>
        {
            UpdateMaximizeGlyph();
            ApplyViewModeWindowSize();
        };
        _viewModel.PropertyChanged += ViewModel_PropertyChanged;
    }

    public bool AllowClose { get; set; }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!AllowClose)
        {
            e.Cancel = true;
            HideToTray();
            return;
        }

        base.OnClosing(e);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        HideToTray();
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e)
    {
        HideToTray();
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
        if (WindowState == WindowState.Minimized)
        {
            Dispatcher.BeginInvoke(new Action(HideToTray));
        }
    }

    private void ToggleMaximize()
    {
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    private void UpdateMaximizeGlyph()
    {
        if (MaximizeGlyph is not null)
        {
            MaximizeGlyph.Text = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
        }
    }

    private void HideToTray()
    {
        ShowInTaskbar = false;
        Hide();

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.IsExpandedView))
        {
            ApplyViewModeWindowSize();
        }

        if (e.PropertyName == nameof(MainViewModel.IsExpandedView) && _viewModel.IsExpandedView)
        {
            Dispatcher.BeginInvoke(new Action(() => SourceTextBox.Focus()));
        }

    }

    private void ApplyViewModeWindowSize()
    {
        if (WindowState != WindowState.Normal)
        {
            return;
        }

        SetCurrentValue(MinWidthProperty, _viewModel.WindowMinWidth);
        SetCurrentValue(MinHeightProperty, _viewModel.WindowMinHeight);
        SetCurrentValue(WidthProperty, _viewModel.WindowWidth);
        SetCurrentValue(HeightProperty, _viewModel.WindowHeight);
    }

    private async void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        var app = (App)System.Windows.Application.Current;
        var previousSettings = app.CloneSettings();
        var window = new SettingsWindow(app.Settings, app.HistoryRepository)
        {
            Owner = this
        };

        if (window.ShowDialog() == true)
        {
            _viewModel.StatusMessage = await app.ApplyAndSaveSettingsAsync(previousSettings).ConfigureAwait(true);
        }
    }

    private void HistoryButton_Click(object sender, RoutedEventArgs e)
    {
        var app = (App)System.Windows.Application.Current;
        var window = new HistoryWindow(app.HistoryRepository)
        {
            Owner = this
        };
        window.HistoryItemSelected += async (_, item) => await _viewModel.LoadHistoryItemAsync(item).ConfigureAwait(true);
        window.ShowDialog();
    }

    private void TemplatesButton_Click(object sender, RoutedEventArgs e)
    {
        var window = new TemplatesWindow(_viewModel)
        {
            Owner = this
        };
        window.ShowDialog();
    }

    private void TypeBadgeButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is WpfButton { ContextMenu: not null } button)
        {
            button.ContextMenu.PlacementTarget = button;
            button.ContextMenu.IsOpen = true;
        }
    }

    private void QrPreview_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        AnimateTaggedButton(sender, 0.78);
    }

    private void QrPreview_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        AnimateTaggedButton(sender, 0);
    }

    private void QrZoomButton_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (sender is WpfButton button)
        {
            AnimateOpacity(button, 1);
        }
    }

    private void QrZoomButton_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (sender is WpfButton button)
        {
            AnimateOpacity(button, button.IsMouseOver ? 1 : 0.78);
        }
    }

    private void FieldChrome_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        AnimateTaggedElement(sender, 0.78);
    }

    private void FieldChrome_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        AnimateTaggedElement(sender, 0);
    }

    private void FieldToolbar_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (sender is UIElement element)
        {
            AnimateOpacity(element, 1);
        }
    }

    private void FieldToolbar_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (sender is not FrameworkElement element)
        {
            return;
        }

        var parentField = element.Parent as FrameworkElement;
        if (parentField?.IsMouseOver == true)
        {
            AnimateOpacity(element, 0.78);
            return;
        }

        AnimateOpacity(element, 0);
    }

    private void QrZoomBackdrop_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _viewModel.CloseQrZoomCommand.Execute(null);
    }

    private void QrZoomDialog_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
    }

    private void QrZoomImage_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _viewModel.CloseQrZoomCommand.Execute(null);
        e.Handled = true;
    }

    private static void AnimateTaggedButton(object sender, double opacity)
    {
        if (sender is FrameworkElement { Tag: WpfButton button })
        {
            AnimateOpacity(button, opacity);
        }
    }

    private static void AnimateTaggedElement(object sender, double opacity)
    {
        if (sender is FrameworkElement { Tag: UIElement element })
        {
            AnimateOpacity(element, opacity);
        }
    }

    private static void AnimateOpacity(UIElement element, double opacity)
    {
        element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation
        {
            To = opacity,
            Duration = TimeSpan.FromMilliseconds(180),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        });
    }
}
