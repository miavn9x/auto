using System.Drawing;
using AutoDock.DeviceResearch.Models;
using AutoDock.DailyQuest.Models;
using AutoDock.DailyQuest.Services;

namespace AutoDock.DailyQuest.DesktopUI;

/// <summary>Builds the daily quest selection controls for the activity settings panel.</summary>
public static class DailyQuestConfigurationPanel
{
    public static Control Create(
        DeviceResearchRecord profile,
        Action save,
        ToolTip toolTip,
        Color background,
        Color foreground)
    {
        var enabledQuestIds = profile.EnabledDailyQuestIds.ToHashSet(StringComparer.Ordinal);
        var list = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = background,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };

        var orderRow = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = background,
            Margin = new Padding(0, 0, 0, 6),
            Padding = Padding.Empty
        };
        orderRow.Controls.Add(new Label
        {
            Text = "Thứ tự chạy",
            AutoSize = true,
            ForeColor = foreground,
            BackColor = background,
            Font = new Font("Segoe UI", 9f),
            Margin = new Padding(0, 5, 8, 0)
        });
        var orderSelector = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 142,
            Height = 25,
            BackColor = background,
            ForeColor = foreground,
            Font = new Font("Segoe UI", 9f),
            Margin = Padding.Empty
        };
        orderSelector.Items.AddRange(["Ngẫu nhiên", "Tuần tự"]);
        orderSelector.SelectedIndex = string.Equals(
            profile.DailyQuestExecutionOrder,
            nameof(DailyQuestExecutionOrder.Sequential),
            StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        orderSelector.SelectedIndexChanged += (_, _) =>
        {
            profile.DailyQuestExecutionOrder = orderSelector.SelectedIndex == 1
                ? nameof(DailyQuestExecutionOrder.Sequential)
                : nameof(DailyQuestExecutionOrder.Random);
            save();
        };
        toolTip.SetToolTip(orderSelector, "Mỗi nhiệm vụ chạy xong mới lấy nhiệm vụ kế tiếp.");
        orderRow.Controls.Add(orderSelector);
        list.Controls.Add(orderRow);

        foreach (var quest in DailyQuestCatalog.All)
        {
            var questCheck = new CheckBox
            {
                Text = quest.Title,
                AutoSize = true,
                Checked = enabledQuestIds.Contains(quest.Id),
                ForeColor = foreground,
                BackColor = background,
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
                profile.EnabledDailyQuestIds = DailyQuestCatalog.All
                    .Where(option => enabledQuestIds.Contains(option.Id))
                    .Select(option => option.Id)
                    .ToArray();
                save();
            };
            list.Controls.Add(questCheck);
        }

        return list;
    }
}
