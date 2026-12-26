using AutoDock.DailyQuest.DesktopUI;

namespace AutoDock.DesktopUI;

/// <summary>Scrollable panel that rebuilds the settings for the active device or a selected activity.</summary>
internal sealed class ActivityConfigurationPanel : Panel
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Func<DeviceRow?> DeviceProvider { get; set; } = () => null;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Func<string?> SettingsTitleProvider { get; set; } = () => null;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action SaveRequested { get; set; } = () => { };

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action<DeviceRow> AccountConflictCancelled { get; set; } = _ => { };

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action<string, DeviceRow?> LogRequested { get; set; } = (_, _) => { };

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action MarkDirty { get; set; } = () => { };

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public ToolTip ToolTip { get; set; } = new();

    public ActivityConfigurationPanel()
    {
        Dock = DockStyle.Fill;
        BackColor = DarkPalette.PanelBg;
        AutoScroll = true;
        Visible = false;
        MouseEnter += (_, _) =>
        {
            if (Form.ActiveForm == FindForm()) Focus();
        };
    }

    public void Rebuild()
    {
        if (SettingsTitleProvider() is not null)
        {
            RebuildSelectedActivityConfiguration();
            return;
        }

        SuspendLayout();
        Controls.Clear();

        var body = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = DarkPalette.PanelBg,
            Padding = new Padding(10, 12, 8, 8),
            Margin = new Padding(0)
        };

        var row = DeviceProvider();
        if (row is null)
        {
            body.Controls.Add(new Label
            {
                Text = "Chọn một giả lập ở danh sách phía trên để cấu hình.",
                AutoSize = true,
                ForeColor = DarkPalette.TextMuted,
                Margin = new Padding(0, 0, 0, 8)
            });
        }
        else
        {
            body.Controls.Add(new Label
            {
                Text = row.Name,
                AutoSize = true,
                ForeColor = DarkPalette.OnlineBlue,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Margin = new Padding(0, 0, 0, 10)
            });

            var closeEvent = new CheckBox
            {
                Text = "Đóng banner sự kiện khi vào game",
                AutoSize = true,
                Checked = row.Profile.CloseEventBanner,
                ForeColor = DarkPalette.TextPrimary,
                BackColor = DarkPalette.PanelBg,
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
                MarkDirty();
                SaveRequested();
                LogRequested(closeEvent.Checked
                    ? "Đã bật xử lý banner sự kiện khi vào game. Nhấn Lưu để ghi cấu hình riêng của giả lập."
                    : "Đã tắt xử lý banner sự kiện; lần vào game tiếp theo sẽ bỏ qua.", row);
            };
            body.Controls.Add(closeEvent);

            var restartRow = new FlowLayoutPanel
            {
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = DarkPalette.PanelBg,
                Margin = new Padding(0, 2, 0, 4),
                Padding = Padding.Empty
            };
            var restartOnConflict = new CheckBox
            {
                Text = "Khởi động lại khi tài khoản đăng nhập nơi khác",
                AutoSize = true,
                Checked = row.Profile.RestartAfterOtherDeviceLogin,
                ForeColor = DarkPalette.TextPrimary,
                BackColor = DarkPalette.PanelBg,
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
                BackColor = DarkPalette.PillBg,
                ForeColor = DarkPalette.TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9f),
                Margin = new Padding(0, 2, 4, 0)
            };
            var delayLabel = new Label
            {
                Text = "phút chờ",
                AutoSize = true,
                ForeColor = DarkPalette.TextMuted,
                Font = new Font("Segoe UI", 9f),
                Margin = new Padding(0, 5, 0, 0)
            };
            restartOnConflict.CheckedChanged += (_, _) =>
            {
                if (row.Profile.RestartAfterOtherDeviceLogin == restartOnConflict.Checked) return;
                row.Profile.RestartAfterOtherDeviceLogin = restartOnConflict.Checked;
                if (!restartOnConflict.Checked) AccountConflictCancelled(row);
                MarkDirty();
                SaveRequested();
                LogRequested(restartOnConflict.Checked
                    ? $"Đã bật restart khi phát hiện tài khoản đăng nhập ở thiết bị khác; chờ {delayMinutes.Value} phút. Nhấn Lưu để lưu cấu hình."
                    : "Đã tắt restart khi phát hiện tài khoản đăng nhập ở thiết bị khác.", row);
            };
            delayMinutes.ValueChanged += (_, _) =>
            {
                var value = decimal.ToInt32(delayMinutes.Value);
                if (row.Profile.OtherDeviceLoginRestartDelayMinutes == value) return;
                row.Profile.OtherDeviceLoginRestartDelayMinutes = value;
                if (row.Profile.RestartAfterOtherDeviceLogin) AccountConflictCancelled(row);
                MarkDirty();
                SaveRequested();
            };
            restartRow.Controls.Add(restartOnConflict);
            restartRow.Controls.Add(delayMinutes);
            restartRow.Controls.Add(delayLabel);
            body.Controls.Add(restartRow);

        }

        Controls.Add(body);
        ResumeLayout();
    }

    private void RebuildSelectedActivityConfiguration()
    {
        SuspendLayout();
        Controls.Clear();

        var body = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = DarkPalette.PanelBg,
            Padding = new Padding(10, 12, 8, 8),
            Margin = new Padding(0)
        };
        var row = DeviceProvider();
        if (row is null)
        {
            body.Controls.Add(new Label
            {
                Text = "Chọn một giả lập và mở cài đặt của activity cần cấu hình.",
                AutoSize = true,
                ForeColor = DarkPalette.TextMuted,
                Margin = new Padding(0, 0, 0, 8)
            });
        }
        else
        {
            if (SettingsTitleProvider() == "Làm nhiệm vụ ngày")
            {
                body.Controls.Add(DailyQuestConfigurationPanel.Create(
                    row.Profile,
                    () =>
                    {
                        MarkDirty();
                        SaveRequested();
                    },
                    ToolTip,
                    DarkPalette.PanelBg,
                    DarkPalette.TextPrimary));
            }
        }

        Controls.Add(body);
        ResumeLayout();
    }
}
