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
    private void PaintLeftList(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        const int rowHeight = 28;
        var width = leftListPanel.ClientSize.Width;
        var scrollY = -leftListPanel.AutoScrollPosition.Y;

        if (showingActivities)
        {
            var currentActivities = ActiveActivities;
            if (currentActivities.Count == 0)
            {
                if (leftListPanel.AutoScrollMinSize != Size.Empty) leftListPanel.AutoScrollMinSize = Size.Empty;
                TextRenderer.DrawText(
                    g,
                    "Chọn một giả lập ở danh sách phía trên để xem chức năng.",
                    Font,
                    new Rectangle(0, 0, width, leftListPanel.ClientSize.Height),
                    TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            var neededSize = new Size(0, currentActivities.Count * rowHeight);
            if (leftListPanel.AutoScrollMinSize != neededSize) leftListPanel.AutoScrollMinSize = neededSize;
            scrollY = -leftListPanel.AutoScrollPosition.Y;
            for (var i = 0; i < currentActivities.Count; i++)
            {
                var y = i * rowHeight - scrollY;
                if (y + rowHeight < 0 || y > leftListPanel.ClientSize.Height) continue;

                var item = currentActivities[i];
                if (i == hoveredActivityIndex)
                {
                    using var hoverBrush = new SolidBrush(RowHoverBg);
                    g.FillRectangle(hoverBrush, 0, y, width, rowHeight);
                }

                DrawCheckbox(g, new Rectangle(6, y + 7, 14, 14), item.Enabled);

                const int settingsWidth = 38;
                var textWidth = Math.Max(80, width - settingsWidth - 36);
                TextRenderer.DrawText(
                    g,
                    item.Title,
                    Font,
                    new Rectangle(28, y, textWidth, rowHeight),
                    item.Enabled ? TextPrimary : Color.FromArgb(190, 200, 212),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                var badgeRect = GetActivitySettingsRect(width, y, rowHeight, settingsWidth);
                var isSettingsHovered = i == hoveredSettingsIndex;
                using var pillBrush = new SolidBrush(isSettingsHovered ? RowSelectedBg : PillBg);
                using var pillPen = new Pen(isSettingsHovered ? OnlineBlue : BorderColor, 1);
                g.FillRectangle(pillBrush, badgeRect);
                g.DrawRectangle(pillPen, badgeRect);
                DrawSettingsGearIcon(g, badgeRect, isSettingsHovered ? TextPrimary : TextMuted);
            }
            return;
        }

        leftListPanel.AutoScrollMinSize = new Size(0, miscSettings.Count * rowHeight);
        for (var i = 0; i < miscSettings.Count; i++)
        {
            var y = i * rowHeight - scrollY;
            if (y + rowHeight < 0 || y > leftListPanel.ClientSize.Height) continue;

            var (key, value) = miscSettings[i];
            TextRenderer.DrawText(
                g,
                key,
                Font,
                new Rectangle(6, y, 130, rowHeight),
                TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            TextRenderer.DrawText(
                g,
                value,
                Font,
                new Rectangle(140, y, Math.Max(80, width - 146), rowHeight),
                TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    private void LeftList_MouseMove(object? sender, MouseEventArgs e)
    {
        if (!showingActivities) return;
        var currentActivities = ActiveActivities;
        const int rowHeight = 28;
        var scrollY = -leftListPanel.AutoScrollPosition.Y;
        var index = (e.Y + scrollY) / rowHeight;
        if (index < 0 || index >= currentActivities.Count) index = -1;

        var settingsIndex = -1;
        if (index >= 0)
        {
            var y = index * rowHeight - scrollY;
            var badgeRect = GetActivitySettingsRect(leftListPanel.ClientSize.Width, y, rowHeight, 38);
            if (badgeRect.Contains(e.Location)) settingsIndex = index;
        }

        leftListPanel.Cursor = index >= 0 ? Cursors.Hand : Cursors.Default;
        if (index != hoveredActivityIndex || settingsIndex != hoveredSettingsIndex)
        {
            hoveredActivityIndex = index;
            hoveredSettingsIndex = settingsIndex;
            leftListPanel.Invalidate();
        }
    }

    private void LeftList_MouseClick(object? sender, MouseEventArgs e)
    {
        if (!showingActivities) return;
        var currentActivities = ActiveActivities;
        const int rowHeight = 28;
        var scrollY = -leftListPanel.AutoScrollPosition.Y;
        var index = (e.Y + scrollY) / rowHeight;
        if (index < 0 || index >= currentActivities.Count) return;

        var item = currentActivities[index];
        var y = index * rowHeight - scrollY;
        var checkboxRect = new Rectangle(2, y + 2, 22, rowHeight - 4);
        if (checkboxRect.Contains(e.Location))
        {
            item.Enabled = !item.Enabled;
            MarkListDirty();
            leftListPanel.Invalidate();
            AddLog($"{(item.Enabled ? "Đã bật" : "Đã tắt")} chức năng: {item.Title}", GetActiveDevice());
            return;
        }

        OpenActivitySettings(item);
    }

    private static Rectangle GetActivitySettingsRect(int width, int y, int rowHeight, int badgeWidth) =>
        new(width - badgeWidth - 6, y + 3, badgeWidth, rowHeight - 6);

    private static void DrawSettingsGearIcon(Graphics g, Rectangle bounds, Color color)
    {
        var cx = bounds.Left + bounds.Width / 2f;
        var cy = bounds.Top + bounds.Height / 2f;
        const float outerR = 6.2f;
        const float innerR = 4.4f;
        const float holeR = 2.1f;

        using var pen = new Pen(color, 1.5f);
        for (var i = 0; i < 8; i++)
        {
            var angle = i * (MathF.PI / 4f);
            var cos = MathF.Cos(angle);
            var sin = MathF.Sin(angle);
            g.DrawLine(pen, cx + cos * innerR, cy + sin * innerR, cx + cos * outerR, cy + sin * outerR);
        }

        g.DrawEllipse(pen, cx - innerR, cy - innerR, innerR * 2f, innerR * 2f);
        using var holeBrush = new SolidBrush(PillBg);
        g.FillEllipse(holeBrush, cx - holeR, cy - holeR, holeR * 2f, holeR * 2f);
        g.DrawEllipse(pen, cx - holeR, cy - holeR, holeR * 2f, holeR * 2f);
    }

    private void OpenActivitySettings(ActivityItem item)
    {
        selectedConfigActivity = item;
        SwitchLeftTab(false);
    }

    private void RebuildMiscPanel()
    {
        miscPanel.SuspendLayout();
        miscPanel.Controls.Clear();

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            BackColor = PanelBg,
            Padding = new Padding(4, 6, 6, 6)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var row = 0;
        if (selectedConfigActivity is not null)
        {
            var activity = selectedConfigActivity;
            var headerBar = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 2,
                BackColor = PanelBg,
                Margin = new Padding(0, 0, 0, 8)
            };
            headerBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            headerBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            headerBar.Controls.Add(new Label
            {
                Text = activity.Title.ToUpperInvariant(),
                AutoSize = true,
                ForeColor = OnlineBlue,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Margin = new Padding(0, 4, 0, 0)
            }, 0, 0);

            var backBtn = DialogButton("← QUAY LẠI", false);
            backBtn.MinimumSize = new Size(92, 24);
            backBtn.Click += (_, _) => SwitchLeftTab(true);
            headerBar.Controls.Add(backBtn, 1, 0);

            layout.Controls.Add(headerBar, 0, row);
            layout.SetColumnSpan(headerBar, 2);
            row++;

            AddSettingRow(
                layout,
                row++,
                "Kích hoạt",
                activity.Enabled ? "Đã bật (đã tích checkbox)" : "Chưa bật (tích checkbox ở ACTIVITIES để bật)",
                activity.Enabled ? OnlineBlue : TextMuted);
            AddSettingRow(layout, row++, "Giả lập", GetActiveDevice()?.Name ?? "Chưa chọn", TextPrimary);
            AddSettingRow(layout, row++, "Trạng thái", activity.Note, TextMuted);

            var divider = new Panel
            {
                Height = 1,
                Dock = DockStyle.Top,
                BackColor = BorderColor,
                Margin = new Padding(0, 4, 0, 8)
            };
            layout.Controls.Add(divider, 0, row);
            layout.SetColumnSpan(divider, 2);
            row++;
        }

        AddSettingRow(layout, row++, "Kết nối", miscSettings[0].Value, TextPrimary);

        layout.Controls.Add(new Label
        {
            Text = "Làm mới ADB (giây)",
            AutoSize = true,
            ForeColor = TextMuted,
            Margin = new Padding(0, 6, 0, 6)
        }, 0, row);
        var intervalInput = new NumericUpDown
        {
            Minimum = 2,
            Maximum = 60,
            Value = Math.Clamp(refreshTimer.Interval / 1000, 2, 60),
            Width = 72,
            BackColor = PillBg,
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 3, 0, 6)
        };
        intervalInput.ValueChanged += (_, _) =>
        {
            var sec = (int)intervalInput.Value;
            refreshTimer.Interval = sec * 1000;
            miscSettings[1] = ("Làm mới thiết bị", $"{sec} giây");
        };
        layout.Controls.Add(intervalInput, 1, row++);

        AddSettingRow(layout, row++, "Chạy nền", miscSettings[2].Value, TextPrimary);
        AddSettingRow(layout, row++, "Nguồn nhiệm vụ", miscSettings[3].Value, TextMuted);

        miscPanel.Controls.Add(layout);
        miscPanel.ResumeLayout();
    }

    private static void AddSettingRow(TableLayoutPanel body, int rowIndex, string label, string value, Color valueColor)
    {
        body.Controls.Add(new Label
        {
            Text = label,
            AutoSize = true,
            ForeColor = TextMuted,
            Margin = new Padding(0, 4, 0, 6)
        }, 0, rowIndex);
        body.Controls.Add(new Label
        {
            Text = value,
            AutoSize = true,
            ForeColor = valueColor,
            Margin = new Padding(0, 4, 0, 6)
        }, 1, rowIndex);
    }

    private static Button DialogButton(string text, bool primary)
    {
        var btn = new Button
        {
            Text = text,
            AutoSize = true,
            MinimumSize = new Size(84, 28),
            FlatStyle = FlatStyle.Flat,
            BackColor = primary ? RowSelectedBg : PillBg,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 8.5f, primary ? FontStyle.Bold : FontStyle.Regular),
            Margin = new Padding(6, 0, 0, 0),
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderColor = primary ? OnlineBlue : BorderColor;
        btn.FlatAppearance.BorderSize = 1;
        return btn;
    }

}
