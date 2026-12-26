namespace AutoDock.DesktopUI;

/// <summary>System tray icon and its menu, independent of the main form.</summary>
internal sealed class TrayIconHost : IDisposable
{
    private readonly NotifyIcon trayIcon;
    private readonly ContextMenuStrip trayMenu;
    private readonly ToolStripMenuItem openItem;
    private readonly ToolStripMenuItem exitItem;
    private bool hintShown;

    public TrayIconHost(string tooltipText)
    {
        trayMenu = new ContextMenuStrip();
        openItem = new ToolStripMenuItem("Mở AutoDock");
        exitItem = new ToolStripMenuItem("Thoát hẳn AutoDock");
        trayMenu.Items.Add(openItem);
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add(exitItem);

        trayIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = tooltipText,
            Visible = true,
            ContextMenuStrip = trayMenu
        };

        openItem.Click += (_, _) => RestoreRequested?.Invoke();
        exitItem.Click += (_, _) => ExitRequested?.Invoke();
        trayIcon.DoubleClick += (_, _) => RestoreRequested?.Invoke();
    }

    public event Action? RestoreRequested;
    public event Action? ExitRequested;

    public void ShowHiddenHint()
    {
        if (hintShown) return;
        hintShown = true;
        trayIcon.ShowBalloonTip(
            2500,
            "AutoDock vẫn chạy ngầm",
            "ADB vẫn được quét và auto vẫn chạy. Bấm đúp biểu tượng ở khay để mở lại; chuột phải để thoát hẳn.",
            ToolTipIcon.Info);
    }

    public void Dispose()
    {
        trayIcon.Visible = false;
        trayIcon.Dispose();
        trayMenu.Dispose();
    }
}
