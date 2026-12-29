using AutoDock.DailyQuest.Models;
using AutoDock.DailyQuest.Services;
using AutoDock.DailyQuest.DesktopUI;
using AutoDock.GameConnection.Services;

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
                if (activeDevice is not null)
                {
                    dailyTaskPanelDispatchedKeys.Remove(activeDevice.Key);
                    CancelLoginClaim(activeDevice);
                    CancelHeroRecruitmentFreeRetry(activeDevice);
                    ClearLoginLogs(activeDevice);
                }
                AddLog("Đã tắt Làm nhiệm vụ ngày.", activeDevice);
            }
            else if (activeDevice is null)
            {
                AddLog("Đã bật Làm nhiệm vụ ngày. Chọn giả lập và bật công tắc tự động để chạy.");
            }
            else if (!activeDevice.Selected)
            {
                AddLog("Đã bật Làm nhiệm vụ ngày. Bật công tắc tự động của giả lập để chạy.", activeDevice);
            }
            else
            {
                _ = DispatchEnabledActivitiesAsync(activeDevice);
            }

            return;
        }

        var logMessage = !item.Enabled
            ? $"Đã tắt {item.Title}."
            : activeDevice is null || !activeDevice.Selected
                ? $"Đã bật {item.Title}. Bật công tắc tự động của giả lập để chạy."
                : $"{item.Title}: chưa được hỗ trợ.";
        AddLog(logMessage, activeDevice);
    }

    private static bool IsLoginQuestSelected(DeviceRow row) =>
        row.Profile.EnabledDailyQuestIds.Contains("login", StringComparer.Ordinal);

    private static bool IsHeroRecruitQuestSelected(DeviceRow row) =>
        row.Profile.EnabledDailyQuestIds.Contains("summon-heroes", StringComparer.Ordinal);

    private bool IsLoginClaimAllowed(DeviceRow row, ActivityItem item, bool requireMasterEnabled) =>
        !shuttingDown &&
        item.Enabled &&
        (!requireMasterEnabled || row.Selected) &&
        IsLoginQuestSelected(row);

    private async Task ClaimLoginTask1001ForActivityAsync(
        DeviceRow row,
        ActivityItem item,
        string serial,
        bool requireMasterEnabled = false)
    {
        if (!IsLoginClaimAllowed(row, item, requireMasterEnabled)) return;

        var cancellation = new CancellationTokenSource();
        if (loginClaimCancellations.Remove(row.Key, out var previous))
        {
            try
            {
                previous.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
        }
        loginClaimCancellations[row.Key] = cancellation;

        try
        {
            var message = await deviceOperations.EnqueueAsync(serial, async () =>
            {
                if (cancellation.IsCancellationRequested ||
                    !IsLoginClaimAllowed(row, item, requireMasterEnabled))
                    return string.Empty;

                return await cocosTaskPanelOpener.ClaimLoginTask1001Async(serial, cancellation.Token);
            });

            if (!cancellation.IsCancellationRequested &&
                IsLoginClaimAllowed(row, item, requireMasterEnabled) &&
                !shuttingDown &&
                !IsDisposed &&
                !string.IsNullOrEmpty(message))
            {
                AddLog(message, row);
            }
        }
        catch (OperationCanceledException)
        {
            // Turning the login switch off cancels the attempt without writing a result log.
        }
        catch (Exception)
        {
            if (!cancellation.IsCancellationRequested &&
                IsLoginClaimAllowed(row, item, requireMasterEnabled) &&
                !shuttingDown &&
                !IsDisposed)
            {
                AddLog("Nhiệm vụ Đăng nhập: chưa nhận được.", row);
            }
        }
        finally
        {
            if (loginClaimCancellations.TryGetValue(row.Key, out var current) &&
                ReferenceEquals(current, cancellation))
            {
                loginClaimCancellations.Remove(row.Key);
            }
            cancellation.Dispose();
        }
    }

    private bool IsHeroRecruitmentAllowed(DeviceRow row, ActivityItem item, bool requireMasterEnabled) =>
        !shuttingDown &&
        item.Enabled &&
        (!requireMasterEnabled || row.Selected) &&
        IsHeroRecruitQuestSelected(row);

    private async Task<HeroRecruitmentTask1002Outcome?> RecruitHeroTask1002ForActivityAsync(
        DeviceRow row,
        ActivityItem item,
        string serial,
        bool requireMasterEnabled = false,
        CancellationToken scheduledRetryToken = default)
    {
        if (!IsHeroRecruitmentAllowed(row, item, requireMasterEnabled)) return null;

        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(scheduledRetryToken);
        if (loginClaimCancellations.Remove(row.Key, out var previous))
        {
            try { previous.Cancel(); }
            catch (ObjectDisposedException) { }
        }
        loginClaimCancellations[row.Key] = cancellation;

        try
        {
            var outcome = await deviceOperations.EnqueueAsync(serial, async () =>
            {
                if (cancellation.IsCancellationRequested ||
                    !IsHeroRecruitmentAllowed(row, item, requireMasterEnabled))
                    return null;

                return await heroRecruitmentTask1002Executor.ExecuteAsync(
                    serial, row.Profile.UseFreeHeroRecruitment, cancellation.Token);
            });

            if (!cancellation.IsCancellationRequested &&
                IsHeroRecruitmentAllowed(row, item, requireMasterEnabled) &&
                !shuttingDown && !IsDisposed && outcome is not null)
                AddLog(outcome.Message, row);
            return outcome;
        }
        catch (OperationCanceledException)
        {
            // Disabling the daily activity cancels the pending recruitment attempt.
            return null;
        }
        catch (Exception ex)
        {
            if (!cancellation.IsCancellationRequested &&
                IsHeroRecruitmentAllowed(row, item, requireMasterEnabled) &&
                !shuttingDown && !IsDisposed)
                AddLog($"Chiêu Mộ Anh Hùng: chưa chuyển được tới màn quay ({ex.Message}).", row);
            return null;
        }
        finally
        {
            if (loginClaimCancellations.TryGetValue(row.Key, out var current) &&
                ReferenceEquals(current, cancellation))
                loginClaimCancellations.Remove(row.Key);
            cancellation.Dispose();
        }
    }

    private void ScheduleHeroRecruitmentFreeRetry(
        DeviceRow row,
        ActivityItem item,
        string serial,
        HeroRecruitmentTask1002Outcome outcome)
    {
        if (!row.Profile.UseFreeHeroRecruitment ||
            !IsHeroRecruitmentAllowed(row, item, requireMasterEnabled: true))
            return;

        CancelHeroRecruitmentFreeRetry(row);
        var delay = TimeSpan.FromMinutes(Random.Shared.Next(55, 66));
        var cancellation = new CancellationTokenSource();
        heroRecruitmentRetryCancellations[row.Key] = cancellation;
        AddLog(
            $"Chiêu Mộ Anh Hùng: chưa xong {FormatQuestProgress(outcome.Progress)}/{FormatQuestProgress(outcome.TargetProgress)}; lượt miễn phí chưa sẵn sàng. Hẹn kiểm tra lại sau {delay.TotalMinutes:0} phút; hàng đợi tiếp tục nhiệm vụ khác.",
            row);
        _ = RetryHeroRecruitmentFreeAfterDelayAsync(row, item, serial, outcome, delay, cancellation);
    }

    private async Task RetryHeroRecruitmentFreeAfterDelayAsync(
        DeviceRow row,
        ActivityItem item,
        string serial,
        HeroRecruitmentTask1002Outcome previousOutcome,
        TimeSpan delay,
        CancellationTokenSource cancellation)
    {
        try
        {
            await Task.Delay(delay, cancellation.Token);
            if (cancellation.IsCancellationRequested ||
                !IsHeroRecruitmentAllowed(row, item, requireMasterEnabled: true))
                return;

            var retrySerial = row.CurrentSerial;
            if (row.State != "ONLINE" || row.CurrentSerialAmbiguous || string.IsNullOrWhiteSpace(retrySerial))
            {
                AddLog("Chiêu Mộ Anh Hùng: tới giờ thử lại nhưng giả lập offline/chưa có serial duy nhất; hẹn lại quanh 1 giờ.", row);
                ScheduleHeroRecruitmentFreeRetry(row, item, serial, previousOutcome);
                return;
            }

            AddLog("Chiêu Mộ Anh Hùng: tới giờ kiểm tra lại lượt miễn phí.", row);
            var outcome = await RecruitHeroTask1002ForActivityAsync(
                row,
                item,
                retrySerial,
                requireMasterEnabled: true,
                scheduledRetryToken: cancellation.Token);
            if (outcome is { FreeRetryRequired: true })
                ScheduleHeroRecruitmentFreeRetry(row, item, serial, outcome);
        }
        catch (OperationCanceledException)
        {
            // A disabled master/activity/quest or changed mode cancels the scheduled attempt.
        }
        finally
        {
            if (heroRecruitmentRetryCancellations.TryGetValue(row.Key, out var current) &&
                ReferenceEquals(current, cancellation))
                heroRecruitmentRetryCancellations.Remove(row.Key);
            cancellation.Dispose();
        }
    }

    private void CancelHeroRecruitmentFreeRetry(DeviceRow row)
    {
        if (!heroRecruitmentRetryCancellations.Remove(row.Key, out var cancellation)) return;
        try { cancellation.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    private static string FormatQuestProgress(int? progress) =>
        progress?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "?";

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
                    ? "Đã bật đóng banner sự kiện khi vào game."
                    : "Đã tắt đóng banner sự kiện.", row);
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
                    ? $"Đã bật tự khởi động lại khi tài khoản đăng nhập nơi khác; chờ {delayMinutes.Value} phút."
                    : "Đã tắt tự khởi động lại khi tài khoản đăng nhập nơi khác.", row);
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
                    DarkPalette.TextPrimary,
                    (questId, selected) =>
                    {
                        if (questId is not ("login" or "summon-heroes")) return;
                        dailyTaskPanelDispatchedKeys.Remove(row.Key);
                        unsupportedAutoLoggedKeys.Remove(row.Key);
                        unsupportedActivityLoggedKeys.Remove(row.Key + "|daily-waiting-for-serial");
                        if (!selected)
                        {
                            if (questId == "summon-heroes") CancelHeroRecruitmentFreeRetry(row);
                            if (!IsLoginQuestSelected(row) && !IsHeroRecruitQuestSelected(row))
                                CancelLoginClaim(row);
                            if (questId == "login") ClearLoginLogs(row);
                            return;
                        }
                        if (row.Selected && row.State == "ONLINE")
                            _ = DispatchEnabledActivitiesAsync(row);
                    },
                    modeChanged =>
                    {
                        CancelHeroRecruitmentFreeRetry(row);
                        if (!dailyTaskDispatchInFlightKeys.Contains(row.Key))
                            dailyTaskPanelDispatchedKeys.Remove(row.Key);
                        if (row.Selected && row.State == "ONLINE")
                            _ = DispatchEnabledActivitiesAsync(row);
                    }));
            }
        }

        configurationPanel.Controls.Add(body);
        configurationPanel.ResumeLayout();
    }
}
