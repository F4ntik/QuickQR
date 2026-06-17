using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using QuickQR.Core.Models;
using QuickQR.Core.Storage;

namespace QuickQR.App;

public partial class HistoryWindow : Window
{
    private readonly HistoryRepository _repository;
    private readonly ObservableCollection<QrHistoryItem> _items = [];

    public HistoryWindow(HistoryRepository repository)
    {
        _repository = repository;
        InitializeComponent();
        HistoryList.ItemsSource = _items;
        Loaded += HistoryWindow_Loaded;
    }

    public event EventHandler<QrHistoryItem>? HistoryItemSelected;

    private async void HistoryWindow_Loaded(object sender, RoutedEventArgs e)
    {
        UpdateMaximizeGlyph();

        var items = await _repository.LoadAsync().ConfigureAwait(true);
        _items.Clear();
        foreach (var item in items)
        {
            _items.Add(item);
        }
    }

    private void UseButton_Click(object sender, RoutedEventArgs e)
    {
        if (HistoryList.SelectedItem is not QrHistoryItem item)
        {
            System.Windows.MessageBox.Show(this, "Выберите запись истории.", "QuickQR", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        HistoryItemSelected?.Invoke(this, item);
        Close();
    }

    private async void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        if (System.Windows.MessageBox.Show(this, "Очистить историю?", "QuickQR", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        await _repository.ClearAsync().ConfigureAwait(true);
        _items.Clear();
    }

    private async void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        if (HistoryList.SelectedItem is not QrHistoryItem item)
        {
            System.Windows.MessageBox.Show(this, "Выберите запись истории.", "QuickQR", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (System.Windows.MessageBox.Show(this, "Удалить выбранную запись?", "QuickQR", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        await _repository.DeleteAsync(item.Id).ConfigureAwait(true);
        _items.Remove(item);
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
        if (HistoryMaximizeGlyph is not null)
        {
            HistoryMaximizeGlyph.Text = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
        }
    }
}
