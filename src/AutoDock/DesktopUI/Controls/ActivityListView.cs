namespace AutoDock.DesktopUI;

/// <summary>Painted list of activities for the selected emulator, with per-row gear buttons.</summary>
internal sealed class ActivityListView : DoubleBufferedPanel
{
    private const int RowHeight = 28;
    private const int SettingsWidth = 38;
    private int hoveredIndex = -1;
    private int hoveredSettingsIndex = -1;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Func<IReadOnlyList<ActivityItem>> ActivitiesProvider { get; set; } = () => [];

    public event Action<ActivityItem>? ActivityToggled;
    public event Action<ActivityItem>? ActivitySettingsClicked;

    public ActivityListView()
    {
        AutoScroll = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        Paint += OnPaintList;
        MouseMove += OnMouseMoveList;
        MouseLeave += OnMouseLeaveList;
        MouseClick += OnMouseClickList;
        Resize += (_, _) => Invalidate();
    }

    public void ClearHover()
    {
        if (hoveredIndex == -1 && hoveredSettingsIndex == -1) return;
        hoveredIndex = -1;
        hoveredSettingsIndex = -1;
        Cursor = Cursors.Default;
        Invalidate();
    }

    private void OnPaintList(object? sender, PaintEventArgs e)
    {
        var activities = ActivitiesProvider();
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        var width = ClientSize.Width;
        if (activities.Count == 0)
        {
            AutoScrollMinSize = Size.Empty;
            TextRenderer.DrawText(
                g,
                "Chọn một giả lập ở danh sách phía trên để xem chức năng.",
                Font,
                new Rectangle(0, 0, width, ClientSize.Height),
                DarkPalette.TextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        AutoScrollMinSize = new Size(0, activities.Count * RowHeight);
        var scrollY = -AutoScrollPosition.Y;
        for (var i = 0; i < activities.Count; i++)
        {
            var y = i * RowHeight - scrollY;
            if (y + RowHeight < 0 || y > ClientSize.Height) continue;

            var item = activities[i];
            if (i == hoveredIndex)
            {
                using var hoverBrush = new SolidBrush(DarkPalette.RowHoverBg);
                g.FillRectangle(hoverBrush, 0, y, width, RowHeight);
            }

            DrawCheckbox(g, new Rectangle(6, y + 7, 14, 14), item.Enabled);
            var textWidth = Math.Max(80, width - SettingsWidth - 36);
            TextRenderer.DrawText(
                g,
                item.Title,
                Font,
                new Rectangle(28, y, textWidth, RowHeight),
                item.Enabled ? DarkPalette.TextPrimary : Color.FromArgb(190, 200, 212),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            var settingsRect = GetActivitySettingsRect(width, y, RowHeight);
            var settingsHovered = i == hoveredSettingsIndex;
            using var settingsBrush = new SolidBrush(settingsHovered ? DarkPalette.RowSelectedBg : DarkPalette.PillBg);
            using var settingsPen = new Pen(settingsHovered ? DarkPalette.OnlineBlue : DarkPalette.BorderColor, 1);
            g.FillRectangle(settingsBrush, settingsRect);
            g.DrawRectangle(settingsPen, settingsRect);
            DrawSettingsGearIcon(g, settingsRect, settingsHovered ? DarkPalette.TextPrimary : DarkPalette.TextMuted);
        }
    }

    private void OnMouseMoveList(object? sender, MouseEventArgs e)
    {
        var activities = ActivitiesProvider();
        var scrollY = -AutoScrollPosition.Y;
        var index = (e.Y + scrollY) / RowHeight;
        if (index < 0 || index >= activities.Count) index = -1;

        var settingsIndex = -1;
        if (index >= 0)
        {
            var y = index * RowHeight - scrollY;
            if (GetActivitySettingsRect(ClientSize.Width, y, RowHeight).Contains(e.Location))
                settingsIndex = index;
        }

        Cursor = index >= 0 ? Cursors.Hand : Cursors.Default;
        if (index != hoveredIndex || settingsIndex != hoveredSettingsIndex)
        {
            hoveredIndex = index;
            hoveredSettingsIndex = settingsIndex;
            Invalidate();
        }
    }

    private void OnMouseLeaveList(object? sender, EventArgs e) => ClearHover();

    private void OnMouseClickList(object? sender, MouseEventArgs e)
    {
        var activities = ActivitiesProvider();
        var scrollY = -AutoScrollPosition.Y;
        var index = (e.Y + scrollY) / RowHeight;
        if (index < 0 || index >= activities.Count) return;

        var item = activities[index];
        var y = index * RowHeight - scrollY;
        if (GetActivitySettingsRect(ClientSize.Width, y, RowHeight).Contains(e.Location))
        {
            ActivitySettingsClicked?.Invoke(item);
            return;
        }

        ActivityToggled?.Invoke(item);
        Invalidate();
    }

    private static Rectangle GetActivitySettingsRect(int width, int y, int rowHeight) =>
        new(width - SettingsWidth - 6, y + 3, SettingsWidth, rowHeight - 6);

    private static void DrawCheckbox(Graphics g, Rectangle rect, bool isChecked)
    {
        using var pen = new Pen(isChecked ? DarkPalette.OnlineBlue : DarkPalette.CheckboxBorder, 1.3f);
        g.DrawRectangle(pen, rect);
        if (!isChecked) return;

        using var checkPen = new Pen(DarkPalette.OnlineBlue, 1.8f);
        g.DrawLines(checkPen,
        [
            new Point(rect.Left + 3, rect.Top + 7),
            new Point(rect.Left + 6, rect.Top + 10),
            new Point(rect.Left + 11, rect.Top + 4)
        ]);
    }

    private static void DrawSettingsGearIcon(Graphics graphics, Rectangle bounds, Color color)
    {
        var centerX = bounds.Left + bounds.Width / 2f;
        var centerY = bounds.Top + bounds.Height / 2f;
        const float outerRadius = 6.2f;
        const float innerRadius = 4.4f;
        const float holeRadius = 2.1f;

        using var pen = new Pen(color, 1.5f);
        for (var i = 0; i < 8; i++)
        {
            var angle = i * (MathF.PI / 4f);
            var cos = MathF.Cos(angle);
            var sin = MathF.Sin(angle);
            graphics.DrawLine(pen, centerX + cos * innerRadius, centerY + sin * innerRadius,
                centerX + cos * outerRadius, centerY + sin * outerRadius);
        }

        graphics.DrawEllipse(pen, centerX - innerRadius, centerY - innerRadius, innerRadius * 2, innerRadius * 2);
        using var holeBrush = new SolidBrush(DarkPalette.PillBg);
        graphics.FillEllipse(holeBrush, centerX - holeRadius, centerY - holeRadius, holeRadius * 2, holeRadius * 2);
        graphics.DrawEllipse(pen, centerX - holeRadius, centerY - holeRadius, holeRadius * 2, holeRadius * 2);
    }
}
