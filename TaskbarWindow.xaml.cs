
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using CodexTaskbarMonitor.Services;

using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace CodexTaskbarMonitor;

public partial class TaskbarWindow : System.Windows.Window
{
    private readonly CodexUsageService _service = new();
    private readonly DispatcherTimer _timer = new();

    private Forms.NotifyIcon? _trayIcon;
    private Forms.ContextMenuStrip? _trayMenu;
    private Forms.ToolStripMenuItem? _visibilityItem;

    private MainWindow? _detailsWindow;
    private bool _refreshing;

    public TaskbarWindow()
    {
        InitializeComponent();

        SetupContextMenu();
        SetupSystemTray();

        _timer.Interval = TimeSpan.FromMinutes(5);
        _timer.Tick += async (_, _) =>
            await RefreshAsync();

        Loaded += async (_, _) =>
        {
            PositionWidget();
            await RefreshAsync();
            _timer.Start();
        };

        Closed += (_, _) =>
        {
            _timer.Stop();

            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }

            _trayMenu?.Dispose();
        };
    }

    private void PositionWidget()
    {
        var workArea = SystemParameters.WorkArea;
        double screenHeight =
            SystemParameters.PrimaryScreenHeight;

        double taskbarHeight =
            screenHeight - workArea.Bottom;

        if (taskbarHeight < Height)
        {
            Left = workArea.Right - Width - 16;
            Top = workArea.Bottom - Height - 4;
            return;
        }

        const double trayReserve = 220;

        Left = workArea.Right - Width - trayReserve;
        Top = workArea.Bottom +
              (taskbarHeight - Height) / 2;
    }

    private async System.Threading.Tasks.Task RefreshAsync()
    {
        if (_refreshing)
            return;

        _refreshing = true;

        try
        {
            var usage = await _service.GetUsageAsync();
            WidgetView.UpdateUsage(usage);
        }
        catch
        {
            WidgetView.ShowUnavailable();
        }
        finally
        {
            _refreshing = false;
        }
    }

    private void OpenDetails()
    {
        if (_detailsWindow == null ||
            !_detailsWindow.IsLoaded)
        {
            _detailsWindow = new MainWindow();

            _detailsWindow.Closed += (_, _) =>
                _detailsWindow = null;

            _detailsWindow.Show();
        }
        else
        {
            _detailsWindow.Activate();
        }
    }

    private void Widget_Click(
        object sender,
        MouseButtonEventArgs e)
    {
        OpenDetails();
    }

    private void ShowWidget()
    {
        Show();
        PositionWidget();
        Activate();
        UpdateVisibilityMenu();
    }

    private void HideWidget()
    {
        Hide();
        UpdateVisibilityMenu();
    }

    private void ToggleWidget()
    {
        if (IsVisible)
            HideWidget();
        else
            ShowWidget();
    }

    private void UpdateVisibilityMenu()
    {
        if (_visibilityItem != null)
        {
            _visibilityItem.Text =
                IsVisible ? "Hide Widget" : "Show Widget";
        }
    }

    private void ExitApplication()
    {
        System.Windows.Application.Current.Shutdown();
    }

    private void SetupContextMenu()
    {
        var menu = new System.Windows.Controls.ContextMenu();

        var refresh = new System.Windows.Controls.MenuItem
        {
            Header = "Refresh Usage"
        };

        refresh.Click += async (_, _) =>
            await RefreshAsync();

        var details = new System.Windows.Controls.MenuItem
        {
            Header = "Open Details"
        };

        details.Click += (_, _) => OpenDetails();

        var hide = new System.Windows.Controls.MenuItem
        {
            Header = "Hide Widget"
        };

        hide.Click += (_, _) => HideWidget();

        var exit = new System.Windows.Controls.MenuItem
        {
            Header = "Exit"
        };

        exit.Click += (_, _) => ExitApplication();

        menu.Items.Add(refresh);
        menu.Items.Add(details);
        menu.Items.Add(hide);
        menu.Items.Add(new Separator());
        menu.Items.Add(exit);

        WidgetView.ContextMenu = menu;
    }

    private void SetupSystemTray()
    {
        _trayMenu = new Forms.ContextMenuStrip();

        var refresh = new Forms.ToolStripMenuItem(
            "Refresh Usage");

        refresh.Click += (_, _) =>
            Dispatcher.BeginInvoke(
                new Action(() =>
                {
                    _ = RefreshAsync();
                }));

        var details = new Forms.ToolStripMenuItem(
            "Open Details");

        details.Click += (_, _) =>
            Dispatcher.BeginInvoke(
                new Action(OpenDetails));

        _visibilityItem = new Forms.ToolStripMenuItem(
            "Hide Widget");

        _visibilityItem.Click += (_, _) =>
            Dispatcher.BeginInvoke(
                new Action(ToggleWidget));

        var exit = new Forms.ToolStripMenuItem("Exit");

        exit.Click += (_, _) =>
            Dispatcher.BeginInvoke(
                new Action(ExitApplication));

        _trayMenu.Items.Add(refresh);
        _trayMenu.Items.Add(details);
        _trayMenu.Items.Add(_visibilityItem);
        _trayMenu.Items.Add(
            new Forms.ToolStripSeparator());
        _trayMenu.Items.Add(exit);

        _trayIcon = new Forms.NotifyIcon
        {
            Icon = new Drawing.Icon(
                System.IO.Path.Combine(
                    AppContext.BaseDirectory,
                    "Assets",
                    "CodexTaskbarMonitor.ico")),
            Text = "Codex Taskbar Monitor",
            ContextMenuStrip = _trayMenu,
            Visible = true
        };

        _trayIcon.DoubleClick += (_, _) =>
            Dispatcher.BeginInvoke(
                new Action(ToggleWidget));
    }
}
