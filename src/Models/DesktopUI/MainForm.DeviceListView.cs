using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.Json;
using AutoDock.DeviceResearch.Models;
using AutoDock.DeviceResearch.Persistence;
using AutoDock.DeviceResearch.Services;
using AutoDock.EmulatorControl.Services;
using AutoDock.V2.Services;

namespace AutoDock.App;

internal sealed partial class MainForm
{
    private void PaintDeviceList(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        const int rowHeight = 28;
        var width = deviceListPanel.ClientSize.Width;
        var neededSize = new Size(0, rows.Count * rowHeight);
        if (deviceListPanel.AutoScrollMinSize != neededSize) deviceListPanel.AutoScrollMinSize = neededSize;
        var scrollY = -deviceListPanel.AutoScrollPosition.Y;

        if (rows.Count == 0)
        {
            TextRenderer.DrawText(
                g,
                "Chưa phát hiện giả lập BlueStacks nào qua ADB.",
                Font,
                new Rectangle(0, 0, width, deviceListPanel.ClientSize.Height),
                TextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        for (var i = 0; i < rows.Count; i++)
        {
            var y = i * rowHeight - scrollY;
            if (y + rowHeight < 0 || y > deviceListPanel.ClientSize.Height) continue;

            var row = rows[i];
            var isSelected = row.Key == activeDeviceKey;
            var isHovered = i == hoveredDeviceIndex;
            var rowRect = new Rectangle(0, y, width, rowHeight);

            if (isSelected || isHovered)
            {
                using var bgBrush = new SolidBrush(isSelected ? RowSelectedBg : RowHoverBg);
                g.FillRectangle(bgBrush, rowRect);
            }

            // Checkbox
            DrawCheckbox(g, new Rectangle(10, y + 7, 14, 14), row.Selected);

            // Emulator mini icon
            DrawEmulatorIcon(g, 34, y + 7);

            // Instance name
            var nameRect = new Rectangle(56, y, 165, rowHeight);
            TextRenderer.DrawText(g, row.Name, Font, nameRect, TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            // State (ONLINE / OFFLINE)
            var stateColor = row.State switch
            {
                "ONLINE" => OnlineBlue,
                "UNRESPONSIVE" => AccentRed,
                _ => TextMuted
            };
            var stateText = row.State switch
            {
                "ONLINE" => "Online",
                "UNRESPONSIVE" => "ADB treo",
                _ => row.State
            };
            var stateRect = new Rectangle(224, y, 72, rowHeight);
            TextRenderer.DrawText(g, stateText, Font, stateRect, stateColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

            // Serials / Aliases
            var serialWidth = Math.Max(80, width - 515);
            var serialRect = new Rectangle(300, y, serialWidth, rowHeight);
            TextRenderer.DrawText(g, row.Serials, Font, serialRect, TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            // Game status
            var gameRect = new Rectangle(Math.Max(380, width - 210), y, 140, rowHeight);
            var gameStatus = GetGameRuntimeLabel(row);
            var gameColor = row.RuntimeStatus?.State switch
            {
                GameRuntimeState.Running or GameRuntimeState.Launching => OnlineBlue,
                GameRuntimeState.Stopped or GameRuntimeState.AnrRecorded or GameRuntimeState.AdbUnresponsive => AccentRed,
                _ => TextMuted
            };
            TextRenderer.DrawText(g, gameStatus, Font, gameRect, gameColor,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            // Delete icon + 3-dot menu icon
            var deleteRect = GetDeviceDeleteRect(width, y, rowHeight);
            var menuRect = GetDeviceMenuRect(width, y, rowHeight);
            DrawDeleteIcon(g, deleteRect, i == hoveredDeviceDeleteIndex ? AccentRed : TextMuted);
            DrawThreeDotsIcon(g, menuRect, i == hoveredDeviceMenuIndex ? OnlineBlue : TextMuted);
        }
    }

    private void DeviceList_MouseMove(object? sender, MouseEventArgs e)
    {
        const int rowHeight = 28;
        var scrollY = -deviceListPanel.AutoScrollPosition.Y;
        var index = (e.Y + scrollY) / rowHeight;
        if (index < 0 || index >= rows.Count) index = -1;

        var deleteIndex = -1;
        var menuIndex = -1;
        if (index >= 0)
        {
            var y = index * rowHeight - scrollY;
            var width = deviceListPanel.ClientSize.Width;
            if (GetDeviceDeleteRect(width, y, rowHeight).Contains(e.Location)) deleteIndex = index;
            else if (GetDeviceMenuRect(width, y, rowHeight).Contains(e.Location)) menuIndex = index;
        }

        deviceListPanel.Cursor = (deleteIndex >= 0 || menuIndex >= 0) ? Cursors.Hand : Cursors.Default;
        if (index != hoveredDeviceIndex || deleteIndex != hoveredDeviceDeleteIndex || menuIndex != hoveredDeviceMenuIndex)
        {
            hoveredDeviceIndex = index;
            hoveredDeviceDeleteIndex = deleteIndex;
            hoveredDeviceMenuIndex = menuIndex;
            deviceListPanel.Invalidate();
        }
    }

    private static List<ActivityItem> CreateDefaultActivities() =>
    [
        new("Đọc nhiệm vụ ngày", "N/A", "Chưa có connector game"),
        new("Theo dõi tiến độ nền", "N/A", "Chưa có nguồn đọc"),
        new("Tự làm mục tiêu", "N/A", "Chưa có executor"),
        new("Nhận thưởng", "N/A", "Chưa xác minh")
    ];

    private DeviceRow? GetActiveDevice() =>
        activeDeviceKey is null ? null : rows.FirstOrDefault(r => r.Key == activeDeviceKey);

    private IReadOnlyList<ActivityItem> ActiveActivities =>
        GetActiveDevice()?.Activities ?? [];

    private void UpdateActiveDeviceBadge()
    {
        var active = GetActiveDevice();
        if (active is null)
        {
            activeDeviceBadge.Text = "Chưa chọn giả lập";
            activeDeviceBadge.ForeColor = TextMuted;
            return;
        }

        activeDeviceBadge.Text = active.Name;
        activeDeviceBadge.ForeColor = OnlineBlue;
    }

    private void SelectActiveDevice(string? key)
    {
        if (activeDeviceKey == key) return;
        activeDeviceKey = key;
        selectedConfigActivity = null;
        hoveredActivityIndex = -1;
        hoveredSettingsIndex = -1;
        UpdateActiveDeviceBadge();
        leftListPanel.Invalidate();
        if (!showingActivities) RebuildMiscPanel();
        RenderActiveLogs();
    }

    private async void DeviceList_MouseClick(object? sender, MouseEventArgs e)
    {
        const int rowHeight = 28;
        var scrollY = -deviceListPanel.AutoScrollPosition.Y;
        var index = (e.Y + scrollY) / rowHeight;
        if (index < 0 || index >= rows.Count) return;

        var row = rows[index];
        SelectActiveDevice(row.Key);
        var y = index * rowHeight - scrollY;
        var width = deviceListPanel.ClientSize.Width;

        if (GetDeviceDeleteRect(width, y, rowHeight).Contains(e.Location))
        {
            RemoveDeviceRow(row);
            return;
        }

        if (GetDeviceMenuRect(width, y, rowHeight).Contains(e.Location) || e.Button == MouseButtons.Right)
        {
            OpenDeviceMenu(row, deviceListPanel.PointToScreen(e.Location));
            deviceListPanel.Invalidate();
            return;
        }

        if (e.X <= 32)
        {
            row.Selected = !row.Selected;
            MarkListDirty();
            UpdateCount();
            await HandleAutoRequestChangedAsync(row);
        }
        deviceListPanel.Invalidate();
    }

    private static Rectangle GetDeviceDeleteRect(int width, int y, int rowHeight) =>
        new(width - 56, y + 3, 24, rowHeight - 6);

    private static Rectangle GetDeviceMenuRect(int width, int y, int rowHeight) =>
        new(width - 30, y + 3, 24, rowHeight - 6);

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
