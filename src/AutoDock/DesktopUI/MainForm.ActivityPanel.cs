using AutoDock.DailyQuest.Models;
using AutoDock.DailyQuest.Services;
using AutoDock.DailyQuest.DesktopUI;

namespace AutoDock.DesktopUI;

internal sealed partial class MainForm
{
    private void OnActivityToggled(ActivityItem item)
    {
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
        var activeDevice = GetActiveDevice();

        if (item.Title == "Làm nhiệm vụ ngày")
        {
            if (!item.Enabled)
            {
                if (activeDevice is not null) dailyTaskPanelDispatchedKeys.Remove(activeDevice.Key);
                AddLog("Đã tắt Làm nhiệm vụ ngày; chức năng này sẽ không được chạy.", activeDevice);
            }
            else if (activeDevice is null)
            {
                AddLog("Đã lưu cấu hình Làm nhiệm vụ ngày; chọn giả lập và bật công tắc tổng để chạy.");
            }
            else if (!activeDevice.Selected)
            {
                AddLog("Đã lưu cấu hình Làm nhiệm vụ ngày; chờ bật công tắc tổng trên danh sách giả lập.", activeDevice);
            }
            else
            {
                _ = DispatchEnabledActivitiesAsync(activeDevice);
            }

            return;
        }

        var logMessage = !item.Enabled
            ? $"Đã tắt chức năng: {item.Title}"
            : activeDevice is null || !activeDevice.Selected
                ? $"Đã bật cấu hình con: {item.Title}. CHƯA CHẠY — công tắc tổng giả lập đang OFF."
                : $"Đã bật cấu hình con: {item.Title}; công tắc tổng đang ON. Chức năng này chưa được hỗ trợ.";
        AddLog(logMessage, activeDevice);
    }

    private async Task ClaimLoginTask1001ForActivityAsync(
        DeviceRow row,
        ActivityItem item,
        string serial,
        bool requireMasterEnabled = false)
    {
        try
        {
            var message = await deviceOperations.EnqueueAsync(serial, async () =>
            {
                if (shuttingDown || !item.Enabled || (requireMasterEnabled && !row.Selected))
                    return "Bỏ qua nhận thưởng Nhiệm vụ Đăng nhập vì chức năng hoặc công tắc tổng đã tắt, hoặc AutoDock đang thoát.";

                return await cocosTaskPanelOpener.ClaimLoginTask1001Async(serial);
            });

            if (!shuttingDown && !IsDisposed) AddLog(message, row);
        }
        catch (Exception ex)
        {
            if (!shuttingDown && !IsDisposed)
                AddLog($"Không nhận được thưởng Nhiệm vụ Đăng nhập trên {serial}: {ex.Message}", row);
        }
    }

    private void OnActivitySettingsClicked(ActivityItem item)
    {
        selectedActivitySettingsTitle = item.Title;
        SwitchLeftTab(LeftPanelTab.Configuration);
    }

    private void RebuildConfigurationPanel()
    {
        if (selectedActivitySettingsTitle is not null)
        {
            RebuildSelectedActivityConfigurationPanel();
            return;
        }

        configurationPanel.SuspendLayout();
        configurationPanel.Controls.Clear();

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

        var row = GetActiveDevice();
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

        }

        configurationPanel.Controls.Add(body);
        configurationPanel.ResumeLayout();
    }

    private void RebuildSelectedActivityConfigurationPanel()
    {
        configurationPanel.SuspendLayout();
        configurationPanel.Controls.Clear();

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
        var row = GetActiveDevice();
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
            if (selectedActivitySettingsTitle == "Làm nhiệm vụ ngày")
            {
                body.Controls.Add(DailyQuestConfigurationPanel.Create(
                    row.Profile,
                    () =>
                    {
                        MarkListDirty();
                        SaveDeviceList();
                    },
                    toolTip,
                    DarkPalette.PanelBg,
                    DarkPalette.TextPrimary));
            }
        }

        configurationPanel.Controls.Add(body);
        configurationPanel.ResumeLayout();
    }
}
