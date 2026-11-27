using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using CodexTaskbarMonitor.Services;

using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace CodexTaskbarMonitor;

public partial class TaskbarWindow : System.Windows.Window
{
    private const int LowQuotaNotifyThreshold = 10;

    private readonly UsageMonitor _monitor = new();
    private readonly DispatcherTimer _timer = new();
    private readonly DispatcherTimer _placementTimer = new();
    private readonly HashSet<string> _notifiedLowWindows = new();

    private Forms.NotifyIcon? _trayIcon;
    private Drawing.Icon? _ownedTrayIcon;
    private Forms.ContextMenuStrip? _trayMenu;
    private Forms.ToolStripMenuItem? _visibilityItem;
    private Forms.ToolStripMenuItem? _trayCodexItem;
    private Forms.ToolStripMenuItem? _trayClaudeItem;
    private Forms.ToolStripMenuItem? _trayAntigravityItem;

    private System.Windows.Controls.MenuItem? _menuCodexItem;
    private System.Windows.Controls.MenuItem? _menuClaudeItem;
    private System.Windows.Controls.MenuItem? _menuAntigravityItem;

    private MainWindow? _detailsWindow;
    private SettingsWindow? _settingsWindow;

    // หน้าต่างที่มี focus ก่อนผู้ใช้คลิก Widget ใช้คืน focus เมื่อใช้งานเสร็จ
    private IntPtr _previousForeground;

    public TaskbarWindow()
    {
        InitializeComponent();

        SetupContextMenu();
        SetupSystemTray();

        _monitor.Changed += OnMonitorChanged;
        OnMonitorChanged();

        _timer.Interval = TimeSpan.FromMinutes(
            _monitor.Settings.RefreshIntervalMinutes);
        _timer.Tick += async (_, _) =>
            await _monitor.RefreshAsync();

        // Taskbar อาจขึ้นมาทับ Widget หรือตำแหน่งเปลี่ยน (เปลี่ยนจอ, DPI, หลับ/ตื่น)
        // ตรวจซ้ำเป็นระยะครอบคลุมทุกกรณีโดยไม่ต้องยุ่งกับ explorer.exe
        _placementTimer.Interval = TimeSpan.FromSeconds(2);
        _placementTimer.Tick += (_, _) => RestorePlacement();

        Loaded += async (_, _) =>
        {
            PositionWidget();
            _placementTimer.Start();
            await _monitor.RefreshAsync();
            _timer.Start();
        };

        Closed += (_, _) =>
        {
            _timer.Stop();
            _placementTimer.Stop();
            _monitor.Changed -= OnMonitorChanged;

            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }

            _ownedTrayIcon?.Dispose();
            _trayMenu?.Dispose();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        // ไม่โผล่ใน Alt+Tab
        // ห้ามใช้ WS_EX_NOACTIVATE: ทำให้เมนูคลิกขวาไม่ปิดเมื่อคลิกข้างนอก
        // และหน้า Details เปิดอยู่หลังแอปอื่นโดยไม่ได้ focus
        IntPtr handle = new WindowInteropHelper(this).Handle;
        int style = GetWindowLong(handle, GWL_EXSTYLE);

        SetWindowLong(handle, GWL_EXSTYLE, style | WS_EX_TOOLWINDOW);
    }

    protected override void OnMouseEnter(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseEnter(e);

        // จำตอนเมาส์เข้า เพราะตอนกดคลิก Windows กำลังสลับ focus จึงอ่านได้ค่า 0
        // จำเฉพาะแอปอื่น ไม่ใช่หน้าต่างของโปรแกรมนี้เอง
        IntPtr foreground = GetForegroundWindow();

        GetWindowThreadProcessId(foreground, out uint processId);

        if (foreground != IntPtr.Zero &&
            processId != (uint)Environment.ProcessId)
            _previousForeground = foreground;
    }

    /// <summary>คืน focus ให้แอปเดิม ถ้า focus ยังค้างอยู่ที่ Widget</summary>
    private void QueueFocusRestore()
    {
        // รอให้ handler ของเมนูทำงานก่อน เช่น Open Details ต้องได้ focus ไป
        Dispatcher.BeginInvoke(
            DispatcherPriority.Background,
            new Action(() =>
            {
                IntPtr self = new WindowInteropHelper(this).Handle;

                if (_previousForeground != IntPtr.Zero &&
                    GetForegroundWindow() == self)
                    SetForegroundWindow(_previousForeground);
            }));
    }

    private void RestorePlacement()
    {
        // อย่าดัน Widget ขึ้นทับเมนูที่กำลังเปิดอยู่
        if (!IsVisible ||
            WidgetView.ContextMenu?.IsOpen == true ||
            _trayMenu?.Visible == true)
            return;

        PositionWidget();

        SetWindowPos(
            new WindowInteropHelper(this).Handle,
            HWND_TOPMOST,
            0, 0, 0, 0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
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

        // ต้องเว้นให้พ้นปุ่ม ^ และไอคอน Tray ไม่งั้น Widget จะรับคลิกแทน
        const double trayReserve = 260;

        Left = workArea.Right - Width - trayReserve;
        Top = workArea.Bottom +
              (taskbarHeight - Height) / 2;
    }

    private void OnMonitorChanged()
    {
        WidgetView.Render(_monitor);
        SyncWidgetWidth();
        SyncProviderMenus();
        SyncRefreshInterval();
        CheckLowQuotaNotifications();
    }

    private void SyncWidgetWidth()
    {
        double desiredWidth = _monitor.Settings.EnabledCount >= 3
            ? Widgets.TaskbarWidget.TwoColumnWidth
            : Widgets.TaskbarWidget.SingleColumnWidth;

        if (Math.Abs(Width - desiredWidth) >= 1)
        {
            Width = desiredWidth;
            PositionWidget();
        }
    }

    private void SyncRefreshInterval()
    {
        var desired = TimeSpan.FromMinutes(
            _monitor.Settings.RefreshIntervalMinutes);

        if (_timer.Interval != desired)
            _timer.Interval = desired;
    }

    private void CheckLowQuotaNotifications()
    {
        if (!_monitor.Settings.NotifyBelowTenPercent)
        {
            _notifiedLowWindows.Clear();
            return;
        }

        if (_trayIcon == null || _monitor.IsRefreshing)
            return;

        var alerts = new List<string>();
        bool hasEmpty = false;

        foreach (var provider in _monitor.Providers)
        {
            string fiveKey = $"{provider.Id}:5h";
            string weekKey = $"{provider.Id}:7d";

            if (!_monitor.IsEnabled(provider.Id))
            {
                _notifiedLowWindows.Remove(fiveKey);
                _notifiedLowWindows.Remove(weekKey);
                continue;
            }

            var snapshot = _monitor.GetSnapshot(provider.Id);
            if (snapshot?.Data is not { } data)
                continue;

            CheckWindowNotification(
                fiveKey,
                provider.DisplayName,
                "5 ชั่วโมง",
                data.FiveHourRemaining,
                alerts,
                ref hasEmpty);

            CheckWindowNotification(
                weekKey,
                provider.DisplayName,
                "7 วัน",
                data.WeeklyRemaining,
                alerts,
                ref hasEmpty);
        }

        if (alerts.Count == 0)
            return;

        string title = hasEmpty
            ? "โควตาหมดแล้ว"
            : $"โควตาใกล้หมด (< {LowQuotaNotifyThreshold}%)";

        string body = string.Join(Environment.NewLine, alerts);
        var icon = hasEmpty
            ? Forms.ToolTipIcon.Error
            : Forms.ToolTipIcon.Warning;

        _trayIcon.ShowBalloonTip(5000, title, body, icon);
    }

    private void CheckWindowNotification(
        string key,
        string providerName,
        string windowLabel,
        int remaining,
        List<string> alerts,
        ref bool hasEmpty)
    {
        if (remaining < LowQuotaNotifyThreshold)
        {
            if (_notifiedLowWindows.Add(key))
            {
                if (remaining == 0)
                {
                    hasEmpty = true;
                    alerts.Add($"{providerName}: {windowLabel} หมดแล้ว (0%)");
                }
                else
                {
                    alerts.Add($"{providerName}: {windowLabel} เหลือ {remaining}%");
                }
            }
        }
        else
        {
            _notifiedLowWindows.Remove(key);
        }
    }

    private void ToggleProvider(string providerId)
    {
        _monitor.SetEnabled(
            providerId,
            !_monitor.IsEnabled(providerId));

        // คืนสถานะเมนูให้ตรงกับค่าจริง (กรณีถูกปฏิเสธหรือ WPF สลับเครื่องหมายเอง)
        SyncProviderMenus();
    }

    private void SyncProviderMenus()
    {
        bool codex = _monitor.IsEnabled(ProviderIds.Codex);
        bool claude = _monitor.IsEnabled(ProviderIds.Claude);
        bool antigravity = _monitor.IsEnabled(ProviderIds.Antigravity);

        // ตัวสุดท้ายที่เปิดอยู่ปิดไม่ได้ ต้องเหลืออย่างน้อย 1 ตัว
        bool onlyOne = _monitor.Settings.EnabledCount <= 1;

        if (_menuCodexItem != null)
        {
            _menuCodexItem.IsChecked = codex;
            _menuCodexItem.IsEnabled = !(codex && onlyOne);
        }

        if (_menuClaudeItem != null)
        {
            _menuClaudeItem.IsChecked = claude;
            _menuClaudeItem.IsEnabled = !(claude && onlyOne);
        }

        if (_menuAntigravityItem != null)
        {
            _menuAntigravityItem.IsChecked = antigravity;
            _menuAntigravityItem.IsEnabled = !(antigravity && onlyOne);
        }

        if (_trayCodexItem != null)
        {
            _trayCodexItem.Checked = codex;
            _trayCodexItem.Enabled = !(codex && onlyOne);
        }

        if (_trayClaudeItem != null)
        {
            _trayClaudeItem.Checked = claude;
            _trayClaudeItem.Enabled = !(claude && onlyOne);
        }

        if (_trayAntigravityItem != null)
        {
            _trayAntigravityItem.Checked = antigravity;
            _trayAntigravityItem.Enabled = !(antigravity && onlyOne);
        }
    }

    private void OpenDetails()
    {
        if (_detailsWindow == null ||
            !_detailsWindow.IsLoaded)
        {
            _detailsWindow = new MainWindow(_monitor, OpenSettings);

            // คืน focus ก่อนหน้าต่างถูกทำลาย ไม่เช่นนั้น Windows จะยก focus ให้ Widget
            _detailsWindow.Closing += (sender, _) =>
            {
                if (sender is MainWindow { IsActive: true } &&
                    _previousForeground != IntPtr.Zero)
                    SetForegroundWindow(_previousForeground);
            };

            _detailsWindow.Closed += (_, _) =>
                _detailsWindow = null;

            _detailsWindow.Show();
        }
        else
        {
            if (_detailsWindow.WindowState == WindowState.Minimized)
                _detailsWindow.WindowState = WindowState.Normal;

            _detailsWindow.Activate();
        }
    }

    private void OpenSettings()
    {
        if (_settingsWindow == null ||
            !_settingsWindow.IsLoaded)
        {
            _settingsWindow = new SettingsWindow(_monitor);

            _settingsWindow.Closing += (sender, _) =>
            {
                if (sender is SettingsWindow { IsActive: true } &&
                    _detailsWindow is not { IsLoaded: true } &&
                    _previousForeground != IntPtr.Zero)
                    SetForegroundWindow(_previousForeground);
            };

            _settingsWindow.Closed += (_, _) =>
                _settingsWindow = null;

            _settingsWindow.Show();
        }
        else
        {
            if (_settingsWindow.WindowState == WindowState.Minimized)
                _settingsWindow.WindowState = WindowState.Normal;

            _settingsWindow.Activate();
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
            await _monitor.RefreshAsync();

        var details = new System.Windows.Controls.MenuItem
        {
            Header = "Open Details"
        };

        details.Click += (_, _) => OpenDetails();

        var settings = new System.Windows.Controls.MenuItem
        {
            Header = "Settings"
        };

        settings.Click += (_, _) => OpenSettings();

        _menuCodexItem = new System.Windows.Controls.MenuItem
        {
            Header = "Show Codex",
            IsCheckable = true
        };

        _menuCodexItem.Click += (_, _) =>
            ToggleProvider(ProviderIds.Codex);

        _menuClaudeItem = new System.Windows.Controls.MenuItem
        {
            Header = "Show Claude",
            IsCheckable = true
        };

        _menuClaudeItem.Click += (_, _) =>
            ToggleProvider(ProviderIds.Claude);

        _menuAntigravityItem = new System.Windows.Controls.MenuItem
        {
            Header = "Show Antigravity",
            IsCheckable = true
        };

        _menuAntigravityItem.Click += (_, _) =>
            ToggleProvider(ProviderIds.Antigravity);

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
        menu.Items.Add(settings);
        menu.Items.Add(new Separator());
        menu.Items.Add(_menuCodexItem);
        menu.Items.Add(_menuClaudeItem);
        menu.Items.Add(_menuAntigravityItem);
        menu.Items.Add(new Separator());
        menu.Items.Add(hide);
        menu.Items.Add(new Separator());
        menu.Items.Add(exit);

        menu.Closed += (_, _) => QueueFocusRestore();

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
                    _ = _monitor.RefreshAsync();
                }));

        var details = new Forms.ToolStripMenuItem(
            "Open Details");

        details.Click += (_, _) =>
            Dispatcher.BeginInvoke(
                new Action(OpenDetails));

        var settings = new Forms.ToolStripMenuItem(
            "Settings");

        settings.Click += (_, _) =>
            Dispatcher.BeginInvoke(
                new Action(OpenSettings));

        _trayCodexItem = new Forms.ToolStripMenuItem(
            "Show Codex");

        _trayCodexItem.Click += (_, _) =>
            Dispatcher.BeginInvoke(
                new Action(() => ToggleProvider(ProviderIds.Codex)));

        _trayClaudeItem = new Forms.ToolStripMenuItem(
            "Show Claude");

        _trayClaudeItem.Click += (_, _) =>
            Dispatcher.BeginInvoke(
                new Action(() => ToggleProvider(ProviderIds.Claude)));

        _trayAntigravityItem = new Forms.ToolStripMenuItem(
            "Show Antigravity");

        _trayAntigravityItem.Click += (_, _) =>
            Dispatcher.BeginInvoke(
                new Action(() => ToggleProvider(ProviderIds.Antigravity)));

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
        _trayMenu.Items.Add(settings);
        _trayMenu.Items.Add(
            new Forms.ToolStripSeparator());
        _trayMenu.Items.Add(_trayCodexItem);
        _trayMenu.Items.Add(_trayClaudeItem);
        _trayMenu.Items.Add(_trayAntigravityItem);
        _trayMenu.Items.Add(
            new Forms.ToolStripSeparator());
        _trayMenu.Items.Add(_visibilityItem);
        _trayMenu.Items.Add(
            new Forms.ToolStripSeparator());
        _trayMenu.Items.Add(exit);

        _trayIcon = new Forms.NotifyIcon
        {
            Icon = LoadTrayIcon(),
            Text = "Codex Taskbar Monitor",
            ContextMenuStrip = _trayMenu,
            Visible = true
        };

        _trayIcon.DoubleClick += (_, _) =>
            Dispatcher.BeginInvoke(
                new Action(ToggleWidget));

        _trayIcon.BalloonTipClicked += (_, _) =>
            Dispatcher.BeginInvoke(
                new Action(OpenDetails));
    }

    private Drawing.Icon LoadTrayIcon()
    {
        try
        {
            string iconPath = System.IO.Path.Combine(
                AppContext.BaseDirectory,
                "Assets",
                "CodexTaskbarMonitor.ico");

            if (System.IO.File.Exists(iconPath))
            {
                _ownedTrayIcon = new Drawing.Icon(iconPath);
                return _ownedTrayIcon;
            }
        }
        catch
        {
            // ไฟล์ไอคอนเสียหรืออ่านไม่ได้ -> ใช้ fallback ถัดไป
        }

        try
        {
            string? exePath = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(exePath) &&
                System.IO.File.Exists(exePath))
            {
                var extracted = Drawing.Icon.ExtractAssociatedIcon(exePath);
                if (extracted != null)
                {
                    _ownedTrayIcon = extracted;
                    return _ownedTrayIcon;
                }
            }
        }
        catch
        {
            // ดึงไอคอนจากไฟล์ exe ไม่ได้ -> ใช้ไอคอนระบบ
        }

        return Drawing.SystemIcons.Application;
    }

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;

    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOACTIVATE = 0x0010;

    private static readonly IntPtr HWND_TOPMOST = new(-1);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(
        IntPtr hWnd,
        out uint processId);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int index);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int index, int value);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(
        IntPtr hWnd,
        IntPtr insertAfter,
        int x,
        int y,
        int cx,
        int cy,
        uint flags);
}
