namespace AutoDock.DesktopUI;

internal sealed class TabButtonControl : Control
{
    private bool isActive;

    public TabButtonControl(string text, bool active)
    {
        Text = text;
        isActive = active;
        AutoSize = false;
        Height = 28;
        Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        Cursor = Cursors.Hand;
        Margin = new Padding(0, 0, 12, 0);
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        Width = TextRenderer.MeasureText(text, Font).Width + 10;
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool IsActive
    {
        get => isActive;
        set
        {
            if (isActive == value) return;
            isActive = value;
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(DarkPalette.PanelBg);
        var color = isActive ? DarkPalette.AccentRed : DarkPalette.TextPrimary;
        TextRenderer.DrawText(
            e.Graphics,
            Text,
            Font,
            new Rectangle(0, 0, Width, Height - 4),
            color,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

        if (isActive)
        {
            using var pen = new Pen(DarkPalette.AccentRed, 2);
            e.Graphics.DrawLine(pen, 2, Height - 2, Width - 3, Height - 2);
        }
    }
}
