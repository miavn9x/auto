using AutoDock.GameConnection.Services;

namespace AutoDock.DesktopUI;

/// <summary>Painted list of saved emulators; raises events for row interactions.</summary>
internal sealed class DeviceListView : DoubleBufferedPanel
{
    private const int RowHeight = 28;
    private int hoveredIndex = -1;
    private int hoveredDeleteIndex = -1;
    private int hoveredMenuIndex = -1;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Func<IReadOnlyList<DeviceRow>> RowsProvider { get; set; } = () => [];

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Func<string?> ActiveKeyProvider { get; set; } = () => null;

    public event Action<DeviceRow, Point>? RowClicked;
    public event Action<DeviceRow, Point>? MenuRequested;
    public event Action<DeviceRow>? DeleteRequested;
    public event Action? HoverCleared;

    public DeviceListView()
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
        if (hoveredIndex == -1 && hoveredDeleteIndex == -1 && hoveredMenuIndex == -1) return;
        hoveredIndex = -1;
        hoveredDeleteIndex = -1;
        hoveredMenuIndex = -1;
        Cursor = Cursors.Default;
        Invalidate();
        HoverCleared?.Invoke();
    }

    private void OnPaintList(object? sender, PaintEventArgs e)
    {
        var rows = RowsProvider();
        var activeKey = ActiveKeyProvider();
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        var width = ClientSize.Width;
        var neededSize = new Size(0, rows.Count * RowHeight);
        if (AutoScrollMinSize != neededSize) AutoScrollMinSize = neededSize;
        var scrollY = -AutoScrollPosition.Y;

        if (rows.Count == 0)
        {
            TextRenderer.DrawText(
                g,
                "Chưa phát hiện giả lập BlueStacks nào qua ADB.",
                Font,
                new Rectangle(0, 0, width, ClientSize.Height),
                DarkPalette.TextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        for (var i = 0; i < rows.Count; i++)
        {
            var y = i * RowHeight - scrollY;
            if (y + RowHeight < 0 || y > ClientSize.Height) continue;

            var row = rows[i];
            var isSelected = row.Key == activeKey;
            var isHovered = i == hoveredIndex;
            var rowRect = new Rectangle(0, y, width, RowHeight);

            if (isSelected || isHovered)
            {
                using var bgBrush = new SolidBrush(isSelected ? DarkPalette.RowSelectedBg : DarkPalette.RowHoverBg);
                g.FillRectangle(bgBrush, rowRect);
            }

            DrawCheckbox(g, new Rectangle(10, y + 7, 14, 14), row.Selected);
            DrawEmulatorIcon(g, 34, y + 7);

            var nameRect = new Rectangle(56, y, 165, RowHeight);
            TextRenderer.DrawText(g, row.Name, Font, nameRect, DarkPalette.TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            var stateColor = row.State switch
            {
                "ONLINE" => DarkPalette.OnlineBlue,
                "UNRESPONSIVE" => DarkPalette.AccentRed,
                _ => DarkPalette.TextMuted
            };
            var stateText = row.State switch
            {
                "ONLINE" => "Online",
                "UNRESPONSIVE" => "ADB treo",
                _ => row.State
            };
            var stateRect = new Rectangle(224, y, 72, RowHeight);
            TextRenderer.DrawText(g, stateText, Font, stateRect, stateColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

            var serialWidth = Math.Max(80, width - 515);
            var serialRect = new Rectangle(300, y, serialWidth, RowHeight);
            TextRenderer.DrawText(g, row.Serials, Font, serialRect, DarkPalette.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            var gameRect = new Rectangle(Math.Max(380, width - 210), y, 140, RowHeight);
            var gameStatus = GetGameRuntimeLabel(row);
            var gameColor = row.RuntimeStatus?.State switch
            {
                GameRuntimeState.Running or GameRuntimeState.Launching => DarkPalette.OnlineBlue,
                GameRuntimeState.Stopped or GameRuntimeState.AnrRecorded or GameRuntimeState.AdbUnresponsive => DarkPalette.AccentRed,
                _ => DarkPalette.TextMuted
            };
            TextRenderer.DrawText(g, gameStatus, Font, gameRect, gameColor,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            var deleteRect = GetDeviceDeleteRect(width, y, RowHeight);
            var menuRect = GetDeviceMenuRect(width, y, RowHeight);
            DrawDeleteIcon(g, deleteRect, i == hoveredDeleteIndex ? DarkPalette.AccentRed : DarkPalette.TextMuted);
            DrawThreeDotsIcon(g, menuRect, i == hoveredMenuIndex ? DarkPalette.OnlineBlue : DarkPalette.TextMuted);
        }
    }

    private void OnMouseMoveList(object? sender, MouseEventArgs e)
    {
        var rows = RowsProvider();
        var scrollY = -AutoScrollPosition.Y;
        var index = (e.Y + scrollY) / RowHeight;
        if (index < 0 || index >= rows.Count) index = -1;

        var deleteIndex = -1;
        var menuIndex = -1;
        if (index >= 0)
        {
            var y = index * RowHeight - scrollY;
            var width = ClientSize.Width;
            if (GetDeviceDeleteRect(width, y, RowHeight).Contains(e.Location)) deleteIndex = index;
            else if (GetDeviceMenuRect(width, y, RowHeight).Contains(e.Location)) menuIndex = index;
        }

        Cursor = (deleteIndex >= 0 || menuIndex >= 0) ? Cursors.Hand : Cursors.Default;
        if (index != hoveredIndex || deleteIndex != hoveredDeleteIndex || menuIndex != hoveredMenuIndex)
        {
            hoveredIndex = index;
            hoveredDeleteIndex = deleteIndex;
            hoveredMenuIndex = menuIndex;
            Invalidate();
        }
    }

    private void OnMouseLeaveList(object? sender, EventArgs e) => ClearHover();

    private void OnMouseClickList(object? sender, MouseEventArgs e)
    {
        var rows = RowsProvider();
        var scrollY = -AutoScrollPosition.Y;
        var index = (e.Y + scrollY) / RowHeight;
        if (index < 0 || index >= rows.Count) return;

        var row = rows[index];
        var y = index * RowHeight - scrollY;
        var width = ClientSize.Width;

        if (GetDeviceDeleteRect(width, y, RowHeight).Contains(e.Location))
        {
            DeleteRequested?.Invoke(row);
            return;
        }

        if (GetDeviceMenuRect(width, y, RowHeight).Contains(e.Location) || e.Button == MouseButtons.Right)
        {
            MenuRequested?.Invoke(row, PointToScreen(e.Location));
            Invalidate();
            return;
        }

        RowClicked?.Invoke(row, e.Location);
        Invalidate();
    }

    private static Rectangle GetDeviceDeleteRect(int width, int y, int rowHeight) =>
        new(width - 56, y + 3, 24, rowHeight - 6);

    private static Rectangle GetDeviceMenuRect(int width, int y, int rowHeight) =>
        new(width - 30, y + 3, 24, rowHeight - 6);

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

    private static void DrawEmulatorIcon(Graphics g, int x, int y)
    {
        // Minimal stacked layers icon inspired by BlueStacks
        using var green = new SolidBrush(Color.FromArgb(62, 185, 95));
        using var blue = new SolidBrush(Color.FromArgb(50, 145, 220));
        using var orange = new SolidBrush(Color.FromArgb(230, 140, 45));
        g.FillRectangle(blue, x, y + 8, 13, 4);
        g.FillRectangle(orange, x, y + 4, 13, 4);
        g.FillRectangle(green, x, y, 13, 4);
    }

    private static void DrawDeleteIcon(Graphics g, Rectangle rect, Color color)
    {
        var cx = rect.Left + rect.Width / 2f;
        var cy = rect.Top + rect.Height / 2f;
        const float r = 4.2f;
        using var pen = new Pen(color, 1.5f);
        g.DrawLine(pen, cx - r, cy - r, cx + r, cy + r);
        g.DrawLine(pen, cx + r, cy - r, cx - r, cy + r);
    }

    private static void DrawThreeDotsIcon(Graphics g, Rectangle rect, Color color)
    {
        var cx = rect.Left + rect.Width / 2f;
        var cy = rect.Top + rect.Height / 2f;
        using var brush = new SolidBrush(color);
        g.FillEllipse(brush, cx - 1.5f, cy - 5.5f, 3f, 3f);
        g.FillEllipse(brush, cx - 1.5f, cy - 1.5f, 3f, 3f);
        g.FillEllipse(brush, cx - 1.5f, cy + 2.5f, 3f, 3f);
    }

    private static string GetGameRuntimeLabel(DeviceRow row) => row.RuntimeStatus?.State switch
    {
        GameRuntimeState.Running when row.RuntimeStatus.IsForeground => "Game đang chạy",
        GameRuntimeState.Running => "Game chạy nền",
        GameRuntimeState.Launching => "Đang mở game",
        GameRuntimeState.Stopped => "Game đã thoát",
        GameRuntimeState.NotInstalled => "Chưa cài game",
        GameRuntimeState.Disconnected => "Mất kết nối ADB",
        GameRuntimeState.AdbUnresponsive => "ADB không phản hồi",
        GameRuntimeState.AmbiguousSerial => "Serial không rõ",
        GameRuntimeState.AnrRecorded => "Game báo ANR",
        _ => row.Game
    };
}
