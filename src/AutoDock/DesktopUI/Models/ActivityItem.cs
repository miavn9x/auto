namespace AutoDock.DesktopUI;

internal sealed class ActivityItem(string title, string statusBadge, string note)
{
    public bool Enabled { get; set; }
    public string Title { get; } = title;
    public string StatusBadge { get; } = statusBadge;
    public string Note { get; } = note;
}
