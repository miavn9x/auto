using AutoDock.DailyQuests;

namespace AutoDock.App;

internal sealed partial class MainForm
{
    private void PaintLeftList(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        const int rowHeight = 28;
        var width = leftListPanel.ClientSize.Width;
        var activities = ActiveActivities;
        if (activities.Count == 0)
        {
            leftListPanel.AutoScrollMinSize = Size.Empty;
            TextRenderer.DrawText(
                g,
                "Chọn một giả lập ở danh sách phía trên để xem chức năng.",
                Font,
                new Rectangle(0, 0, width, leftListPanel.ClientSize.Height),
                TextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        leftListPanel.AutoScrollMinSize = new Size(0, activities.Count * rowHeight);
        var scrollY = -leftListPanel.AutoScrollPosition.Y;
        for (var i = 0; i < activities.Count; i++)
        {
            var y = i * rowHeight - scrollY;
            if (y + rowHeight < 0 || y > leftListPanel.ClientSize.Height) continue;

            var item = activities[i];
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

            var settingsRect = GetActivitySettingsRect(width, y, rowHeight, settingsWidth);
            var settingsHovered = i == hoveredActivitySettingsIndex;
            using var settingsBrush = new SolidBrush(settingsHovered ? RowSelectedBg : PillBg);
            using var settingsPen = new Pen(settingsHovered ? OnlineBlue : BorderColor, 1);
            g.FillRectangle(settingsBrush, settingsRect);
            g.DrawRectangle(settingsPen, settingsRect);
            DrawSettingsGearIcon(g, settingsRect, settingsHovered ? TextPrimary : TextMuted);
        }
    }

    private void LeftList_MouseMove(object? sender, MouseEventArgs e)
    {
        if (!showingActivities) return;
        var activities = ActiveActivities;
        const int rowHeight = 28;
        var scrollY = -leftListPanel.AutoScrollPosition.Y;
        var index = (e.Y + scrollY) / rowHeight;
        if (index < 0 || index >= activities.Count) index = -1;

        var settingsIndex = -1;
        if (index >= 0)
        {
            var y = index * rowHeight - scrollY;
            if (GetActivitySettingsRect(leftListPanel.ClientSize.Width, y, rowHeight, 38).Contains(e.Location))
                settingsIndex = index;
        }

        leftListPanel.Cursor = index >= 0 ? Cursors.Hand : Cursors.Default;
        if (index != hoveredActivityIndex || settingsIndex != hoveredActivitySettingsIndex)
        {
            hoveredActivityIndex = index;
            hoveredActivitySettingsIndex = settingsIndex;
            leftListPanel.Invalidate();
        }
    }

    private void LeftList_MouseClick(object? sender, MouseEventArgs e)
    {
        if (!showingActivities) return;
        var activities = ActiveActivities;
        const int rowHeight = 28;
        var scrollY = -leftListPanel.AutoScrollPosition.Y;
        var index = (e.Y + scrollY) / rowHeight;
        if (index < 0 || index >= activities.Count) return;

        var item = activities[index];
        var y = index * rowHeight - scrollY;
        var settingsRect = GetActivitySettingsRect(leftListPanel.ClientSize.Width, y, rowHeight, 38);
        if (settingsRect.Contains(e.Location))
        {
            selectedActivitySettingsTitle = item.Title;
            SwitchLeftTab(false);
            return;
        }

        item.Enabled = !item.Enabled;
        var row = GetActiveDevice();
        MarkListDirty();
        if (row is not null)
        {
            row.Profile.EnabledActivities = row.Activities.Where(activity => activity.Enabled)
                .Select(activity => activity.Title).ToArray();
            SaveDeviceList();
        }
        leftListPanel.Invalidate();
        AddLog($"{(item.Enabled ? "Đã bật" : "Đã tắt")} chức năng: {item.Title}", GetActiveDevice());
    }

    private static Rectangle GetActivitySettingsRect(int width, int y, int rowHeight, int badgeWidth) =>
        new(width - badgeWidth - 6, y + 3, badgeWidth, rowHeight - 6);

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
        using var holeBrush = new SolidBrush(PillBg);
        graphics.FillEllipse(holeBrush, centerX - holeRadius, centerY - holeRadius, holeRadius * 2, holeRadius * 2);
        graphics.DrawEllipse(pen, centerX - holeRadius, centerY - holeRadius, holeRadius * 2, holeRadius * 2);
    }

    private void RebuildConfigurationPanel()
    {
        configurationPanel.SuspendLayout();
        configurationPanel.Controls.Clear();

        var body = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = PanelBg,
            Padding = new Padding(10, 12, 8, 8),
            Margin = new Padding(0)
        };

        var row = GetActiveDevice();
        if (row is null)
        {
            body.Controls.Add(new Label
            {
                Text = "Chọn một giả lập ở danh sách phía trên để cấu hình.",
                AutoSize = true,
                ForeColor = TextMuted,
                Margin = new Padding(0, 0, 0, 8)
            });
        }
        else
        {
            body.Controls.Add(new Label
            {
                Text = row.Name,
                AutoSize = true,
                ForeColor = OnlineBlue,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Margin = new Padding(0, 0, 0, 10)
            });

            var closeEvent = new CheckBox
            {
                Text = "Đóng banner sự kiện khi vào game",
                AutoSize = true,
                Checked = row.Profile.CloseEventBanner,
                ForeColor = TextPrimary,
                BackColor = PanelBg,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f),
                Margin = new Padding(0, 0, 0, 4),
                Cursor = Cursors.Hand
            };
            closeEvent.CheckedChanged += (_, _) =>
            {
                if (row.Profile.CloseEventBanner == closeEvent.Checked) return;
                row.Profile.CloseEventBanner = closeEvent.Checked;
                row.EventBannerCheckProcessId = null;
                row.EventBannerHandledProcessId = null;
                row.EventBannerCheckUntilUtc = DateTimeOffset.MinValue;
                MarkListDirty();
                SaveDeviceList();
                AddLog(closeEvent.Checked
                    ? "Đã bật xử lý banner sự kiện khi vào game. Nhấn Lưu để ghi cấu hình riêng của giả lập."
                    : "Đã tắt xử lý banner sự kiện; lần vào game tiếp theo sẽ bỏ qua.", row);
            };
            body.Controls.Add(closeEvent);

            var restartRow = new FlowLayoutPanel
            {
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = PanelBg,
                Margin = new Padding(0, 2, 0, 4),
                Padding = Padding.Empty
            };
            var restartOnConflict = new CheckBox
            {
                Text = "Khởi động lại khi tài khoản đăng nhập nơi khác",
                AutoSize = true,
                Checked = row.Profile.RestartAfterOtherDeviceLogin,
                ForeColor = TextPrimary,
                BackColor = PanelBg,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f),
                Margin = new Padding(0, 4, 6, 0),
                Cursor = Cursors.Hand
            };
            var delayMinutes = new NumericUpDown
            {
                Minimum = 1,
                Maximum = 120,
                Value = Math.Clamp(row.Profile.OtherDeviceLoginRestartDelayMinutes, 1, 120),
                Width = 58,
                Height = 24,
                BackColor = PillBg,
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9f),
                Margin = new Padding(0, 2, 4, 0)
            };
            var delayLabel = new Label
            {
                Text = "phút chờ",
                AutoSize = true,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 9f),
                Margin = new Padding(0, 5, 0, 0)
            };
            restartOnConflict.CheckedChanged += (_, _) =>
            {
                if (row.Profile.RestartAfterOtherDeviceLogin == restartOnConflict.Checked) return;
                row.Profile.RestartAfterOtherDeviceLogin = restartOnConflict.Checked;
                if (!restartOnConflict.Checked) CancelAccountConflictRestart(row);
                MarkListDirty();
                SaveDeviceList();
                AddLog(restartOnConflict.Checked
                    ? $"Đã bật restart khi phát hiện tài khoản đăng nhập ở thiết bị khác; chờ {delayMinutes.Value} phút. Nhấn Lưu để lưu cấu hình."
                    : "Đã tắt restart khi phát hiện tài khoản đăng nhập ở thiết bị khác.", row);
            };
            delayMinutes.ValueChanged += (_, _) =>
            {
                var value = decimal.ToInt32(delayMinutes.Value);
                if (row.Profile.OtherDeviceLoginRestartDelayMinutes == value) return;
                row.Profile.OtherDeviceLoginRestartDelayMinutes = value;
                if (row.Profile.RestartAfterOtherDeviceLogin) CancelAccountConflictRestart(row);
                MarkListDirty();
                SaveDeviceList();
            };
            restartRow.Controls.Add(restartOnConflict);
            restartRow.Controls.Add(delayMinutes);
            restartRow.Controls.Add(delayLabel);
            body.Controls.Add(restartRow);

            if (selectedActivitySettingsTitle is not null)
            {
                body.Controls.Add(new Label
                {
                    Text = "CÀI ĐẶT CHỨC NĂNG · " + selectedActivitySettingsTitle,
                    AutoSize = true,
                    ForeColor = OnlineBlue,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                    Margin = new Padding(0, 14, 0, 8)
                });

                if (selectedActivitySettingsTitle == "Làm nhiệm vụ ngày")
                {
                    var enabledQuestIds = row.Profile.EnabledDailyQuestIds.ToHashSet(StringComparer.Ordinal);
                    foreach (var quest in DailyQuestCatalog.All)
                    {
                        var questCheck = new CheckBox
                        {
                            Text = quest.Title,
                            AutoSize = true,
                            Checked = enabledQuestIds.Contains(quest.Id),
                            ForeColor = TextPrimary,
                            BackColor = PanelBg,
                            FlatStyle = FlatStyle.Flat,
                            Font = new Font("Segoe UI", 9f),
                            Margin = new Padding(0, 1, 0, 4),
                            Cursor = Cursors.Hand
                        };
                        toolTip.SetToolTip(questCheck, quest.Title);
                        questCheck.CheckedChanged += (_, _) =>
                        {
                            if (questCheck.Checked) enabledQuestIds.Add(quest.Id);
                            else enabledQuestIds.Remove(quest.Id);
                            row.Profile.EnabledDailyQuestIds = DailyQuestCatalog.All
                                .Where(option => enabledQuestIds.Contains(option.Id))
                                .Select(option => option.Id)
                                .ToArray();
                            MarkListDirty();
                            SaveDeviceList();
                        };
                        body.Controls.Add(questCheck);
                    }
                }
                else
                {
                    body.Controls.Add(new Label
                    {
                        Text = "Chức năng này chưa có tuỳ chọn riêng.",
                        AutoSize = true,
                        ForeColor = TextMuted,
                        Margin = new Padding(0, 0, 0, 6)
                    });
                }
            }
        }

        configurationPanel.Controls.Add(body);
        configurationPanel.ResumeLayout();
    }
}
