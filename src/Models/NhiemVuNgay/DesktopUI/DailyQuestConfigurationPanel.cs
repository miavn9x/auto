using System.Drawing;
using AutoDock.DeviceResearch.Models;

namespace AutoDock.NhiemVuNgay.DesktopUI;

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
