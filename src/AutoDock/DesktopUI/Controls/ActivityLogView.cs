namespace AutoDock.DesktopUI;

/// <summary>Read-only activity log display and in-memory log history.</summary>
internal sealed class ActivityLogView : UserControl
{
    private readonly RichTextBox logBox = new();
    private readonly List<string> globalLogs = [];

    public ActivityLogView()
    {
        logBox.Dock = DockStyle.Fill;
        logBox.BackColor = DarkPalette.PanelBg;
        logBox.ForeColor = DarkPalette.TextPrimary;
        logBox.BorderStyle = BorderStyle.None;
        logBox.ReadOnly = true;
        logBox.WordWrap = true;
        logBox.DetectUrls = false;
        logBox.ScrollBars = RichTextBoxScrollBars.Vertical;
        logBox.Font = new Font("Segoe UI", 9f);
        logBox.Margin = new Padding(0, 4, 0, 0);
        Controls.Add(logBox);
    }

    public void Append(string message, DeviceRow? target, string? activeDeviceKey)
    {
        var line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        if (target is null)
        {
            globalLogs.Add(line);
        }
        else
        {
            target.Logs.Add(line);
            if (target.Key != activeDeviceKey) return;
        }

        if (logBox.TextLength > 0) logBox.AppendText(Environment.NewLine);
        logBox.AppendText(line);
        logBox.SelectionStart = logBox.TextLength;
        logBox.ScrollToCaret();
    }

    public void Render(DeviceRow? active)
    {
        var lines = active is null
            ? globalLogs
            : globalLogs.Concat(active.Logs);
        logBox.Text = string.Join(Environment.NewLine, lines);
        logBox.SelectionStart = logBox.TextLength;
        logBox.ScrollToCaret();
    }

    internal IReadOnlyList<string> GlobalLogs => globalLogs;
}
