using System.Drawing;
using System.Windows;
using Forms = System.Windows.Forms;

namespace QuickQR.App.Services;

public sealed class TrayService : IDisposable
{
    private readonly Icon _icon;
    private readonly Forms.ContextMenuStrip _contextMenu;
    private readonly Forms.NotifyIcon _notifyIcon;

    public TrayService(Window window)
    {
        _icon = LoadApplicationIcon();
        _contextMenu = BuildMenu(window);
        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = _icon,
            Text = "QuickQR",
            Visible = true,
            ContextMenuStrip = _contextMenu
        };

        _notifyIcon.DoubleClick += (_, _) => ShowWindow(window);
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.ContextMenuStrip = null;
        _notifyIcon.Icon = null;
        _notifyIcon.Dispose();
        _contextMenu.Dispose();
        _icon.Dispose();
    }

    private static Icon LoadApplicationIcon()
    {
        try
        {
            var streamInfo = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/QuickQR.ico", UriKind.Absolute));
            if (streamInfo is not null)
            {
                using var stream = streamInfo.Stream;
                using var sourceIcon = new Icon(stream);
                return (Icon)sourceIcon.Clone();
            }
        }
        catch
        {
            // Fall back to the system icon if the packaged resource is unavailable.
        }

        return (Icon)SystemIcons.Application.Clone();
    }

    private static Forms.ContextMenuStrip BuildMenu(Window window)
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Открыть", null, (_, _) => ShowWindow(window));
        menu.Items.Add("Скрыть", null, (_, _) => window.Hide());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Выход", null, (_, _) =>
        {
            if (window is MainWindow mainWindow)
            {
                mainWindow.AllowClose = true;
            }

            System.Windows.Application.Current.Shutdown();
        });
        return menu;
    }

    private static void ShowWindow(Window window)
    {
        if (window.WindowState == WindowState.Minimized)
        {
            window.WindowState = WindowState.Normal;
        }

        window.ShowInTaskbar = true;
        if (!window.IsVisible)
        {
            window.Show();
        }

        window.Activate();
        var wasTopmost = window.Topmost;
        window.Topmost = true;
        window.Topmost = wasTopmost;
    }
}
