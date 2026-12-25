namespace AutoDock.App;

internal sealed partial class MainForm
{
    private NotifyIcon? trayIcon;
    private ContextMenuStrip? trayMenu;
    private bool exitRequested;
    private bool trayHintShown;

    private void InitializeBackgroundMode()
    {
        trayMenu = new ContextMenuStrip();
        var openItem = new ToolStripMenuItem("Mở AutoDock");
        openItem.Click += (_, _) => RestoreFromBackground();
        var exitItem = new ToolStripMenuItem("Thoát hẳn AutoDock");
        exitItem.Click += (_, _) => ExitFromBackground();
        trayMenu.Items.Add(openItem);
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add(exitItem);

        trayIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "AutoDock 1.0.0.0 · đang chạy ngầm",
            Visible = true,
            ContextMenuStrip = trayMenu
        };
        trayIcon.DoubleClick += (_, _) => RestoreFromBackground();

        FormClosing += OnMainFormClosing;
        FormClosed += (_, _) => DisposeBackgroundMode();
    }

    private void HideToBackground()
    {
        if (!Visible && !ShowInTaskbar) return;
        Hide();
        ShowInTaskbar = false;
        if (trayHintShown || trayIcon is null) return;
        trayHintShown = true;
        trayIcon.ShowBalloonTip(
            2500,
            "AutoDock vẫn chạy ngầm",
            "ADB vẫn được quét và auto vẫn chạy. Bấm đúp biểu tượng ở khay để mở lại; chuột phải để thoát hẳn.",
            ToolTipIcon.Info);
    }

    private void RestoreFromBackground()
    {
        ShowInTaskbar = true;
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        BringToFront();
    }

    private void ExitFromBackground()
    {
        exitRequested = true;
        Close();
    }

    private void OnMainFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!exitRequested && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            HideToBackground();
            return;
        }

        shuttingDown = true;
        refreshTimer.Stop();
        foreach (var row in rows) CancelAccountConflictRestart(row);
    }

    private void DisposeBackgroundMode()
    {
        if (trayIcon is not null)
        {
            trayIcon.Visible = false;
            trayIcon.Dispose();
            trayIcon = null;
        }
        trayMenu?.Dispose();
        trayMenu = null;
    }
}
