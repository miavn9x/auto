using AutoDock.DailyQuest.Models;

namespace AutoDock.DailyQuest.Services;

public enum DailyQuestExecutionOrder
{
    Sequential,
    Random
}

/// <summary>
/// Creates a single-consumer plan. The caller must await each task before dequeuing the next one.
/// </summary>
public sealed class DailyQuestExecutionQueue
{
    private readonly Queue<DailyQuestFlow> pending;

    private DailyQuestExecutionQueue(IEnumerable<DailyQuestFlow> flows) => pending = new Queue<DailyQuestFlow>(flows);

    public int Count => pending.Count;

    public bool TryDequeue(out DailyQuestFlow? flow)
    {
        if (pending.TryDequeue(out var next))
        {
            flow = next;
            return true;
        }

        flow = null;
        return false;
    }

    public static DailyQuestExecutionQueue Create(
        bool masterEnabled,
        IEnumerable<string> enabledQuestIds,
        IEnumerable<string>? completedQuestIds,
        DailyQuestExecutionOrder order)
    {
        ArgumentNullException.ThrowIfNull(enabledQuestIds);
        if (!masterEnabled) return new DailyQuestExecutionQueue([]);

        var enabled = enabledQuestIds.ToHashSet(StringComparer.Ordinal);
        var completed = completedQuestIds?.ToHashSet(StringComparer.Ordinal) ?? [];
        var flows = DailyQuestFlowCatalog.All
            .Where(flow => enabled.Contains(flow.QuestId) &&
                !completed.Contains(flow.QuestId) &&
                flow.GameTaskId.HasValue &&
                flow.JumpModule.HasValue)
            .ToList();

        if (order == DailyQuestExecutionOrder.Random)
        {
            for (var i = flows.Count - 1; i > 0; i--)
            {
                var j = Random.Shared.Next(i + 1);
                (flows[i], flows[j]) = (flows[j], flows[i]);
            }
        }

        return new DailyQuestExecutionQueue(flows);
    }
}
