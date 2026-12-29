namespace AutoDock.DesktopUI;

internal sealed partial class MainForm
{
    private TrayIconHost? trayHost;

    private void InitializeBackgroundMode()
    {
        trayHost = new TrayIconHost("AutoDock 1.0.0.0 · đang chạy ngầm");
        trayHost.RestoreRequested += RestoreFromBackground;
        trayHost.ExitRequested += ExitFromBackground;

        FormClosing += OnMainFormClosing;
        FormClosed += (_, _) =>
        {
            trayHost?.Dispose();
            trayHost = null;
        };
    }

    private void HideToBackground()
    {
        if (!Visible && !ShowInTaskbar) return;
        Hide();
        ShowInTaskbar = false;
        trayHost?.ShowHiddenHint();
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
        Close();
    }

    private void OnMainFormClosing(object? sender, FormClosingEventArgs e)
    {
        shuttingDown = true;
        refreshTimer.Stop();
        foreach (var row in rows)
        {
            CancelAccountConflictRestart(row);
            CancelLoginClaim(row);
            CancelHeroRecruitmentFreeRetry(row);
        }
    }
}
