using System.Globalization;
using System.Text.Json;

namespace AutoDock.GameConnection.Services;

public sealed record HeroRecruitmentTask1002Outcome(
    string Message,
    bool FreeRetryRequired,
    int? Progress,
    int? TargetProgress);

/// <summary>Runs the task 1002 flow with progress checks between free and ticket draws, without claiming the task reward.</summary>
public sealed class HeroRecruitmentTask1002Executor(CocosTaskPanelOpener cocos)
{
    private const int UiSettleMilliseconds = 1500;

    public async Task<HeroRecruitmentTask1002Outcome> ExecuteAsync(
        string serial,
        bool useFreeAttempt,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serial);
        var marker = $"AUTODOCK_DAILY_TASK_1002:{Guid.NewGuid():N}:";
        var javascript = BuildJavascript(marker, useFreeAttempt ? 0 : 1);
        var payload = await cocos.InvokeJavascriptAndReadMarkerAsync(serial, marker, javascript, cancellationToken);
        var result = ParseResult(payload);
        var latestProgress = result.ReadbackProgress ?? result.Progress;
        var followupDraws = 0;
        string? followupStatus = null;
        string? cleanupStatus = null;
        var resultPopupOpen = result.DrawInvoked;
        var returnedFromExistingRecruitView = false;

        if (!useFreeAttempt && result.DrawInvoked && result.ProgressConfirmed &&
            latestProgress is not null && result.TargetProgress is not null &&
            latestProgress < result.TargetProgress)
        {
            var state = await ReadRecruitmentStateAsync(serial, marker, -1, cancellationToken);
            latestProgress = state.Progress ?? latestProgress;
            while (latestProgress is not null && result.TargetProgress is not null &&
                latestProgress < result.TargetProgress && !state.RewardClaimed)
            {
                if (!state.RecruitWindowFound)
                {
                    followupStatus = "không còn xác nhận được màn Chiêu Mộ";
                    break;
                }

                var remaining = result.TargetProgress.Value - latestProgress.Value;
                var requiredTickets = Math.Max(0, remaining - (state.FreeReady ? 1 : 0));
                if (requiredTickets > 0 && state.TicketCount is null)
                {
                    followupStatus = "chưa đọc được số thẻ trước lượt tiếp";
                    break;
                }
                if (requiredTickets > 0 && state.TicketCount < requiredTickets)
                {
                    followupStatus = $"không đủ thẻ cho phần còn thiếu ({state.TicketCount}/{requiredTickets})";
                    break;
                }

                await cocos.TapRecruitmentResultContinueAsync(serial, cancellationToken);
                followupDraws++;
                resultPopupOpen = true;
                state = await ReadRecruitmentStateAsync(serial, marker, latestProgress.Value, cancellationToken);
                if (!state.ProgressConfirmed)
                {
                    latestProgress = state.Progress ?? latestProgress;
                    followupStatus = "game chưa xác nhận tiến độ sau nút Chiêu Mộ x1";
                    break;
                }
                latestProgress = state.Progress;
            }
        }

        if (result.NavigatedToRecruitView)
        {
            await cocos.ReturnFromRecruitmentToTaskViewAsync(serial, resultPopupOpen, cancellationToken);
        }
        else if (latestProgress is not null && result.TargetProgress is not null &&
            latestProgress >= result.TargetProgress)
        {
            // A previous attempt may have left the recruitment window (or its result popup) open.
            // The early 2/2 return above never navigates through the task row, so explicitly unwind it.
            var state = await ReadRecruitmentStateAsync(serial, marker, -1, cancellationToken);
            var foundExistingRecruitView = state.RecruitWindowFound;
            for (var backAttempt = 0; state.RecruitWindowFound && backAttempt < 2; backAttempt++)
            {
                await cocos.ReturnFromRecruitmentToTaskViewAsync(
                    serial, resultPopupOpen: false, cancellationToken: cancellationToken);
                state = await ReadRecruitmentStateAsync(serial, marker, -1, cancellationToken);
            }

            returnedFromExistingRecruitView = foundExistingRecruitView && !state.RecruitWindowFound;
            if (state.RecruitWindowFound)
                cleanupStatus = "task đã đủ nhưng chưa xác nhận được màn Chiêu Mộ đã đóng";
        }

        var freeRetryRequired = useFreeAttempt && result.NeedsRecruitment &&
            latestProgress is not null && result.TargetProgress is not null &&
            latestProgress < result.TargetProgress &&
            (result.SkipReason == "FreeUnavailable" || result.DrawInvoked);
        var message = FormatResult(result, useFreeAttempt);
        if (returnedFromExistingRecruitView)
            message += "\nChiêu Mộ Anh Hùng: task đã đủ; đã đóng màn Chiêu Mộ và quay lại TaskView.";
        if (cleanupStatus is not null)
            message += $"\nChiêu Mộ Anh Hùng: {cleanupStatus}.";
        if (followupDraws > 0 || followupStatus is not null)
        {
            message += $"\nChiêu Mộ Anh Hùng: đã xử lý thêm {followupDraws} lượt qua nút popup x1; tiến độ hiện tại {FormatProgress(latestProgress)}/2";
            if (followupStatus is not null) message += $" ({followupStatus})";
        }
        return new HeroRecruitmentTask1002Outcome(
            message,
            freeRetryRequired,
            latestProgress,
            result.TargetProgress);
    }

    private async Task<HeroRecruitmentTask1002Readback> ReadRecruitmentStateAsync(
        string serial,
        string marker,
        int beforeProgress,
        CancellationToken cancellationToken)
    {
        var readMarker = marker + "READ:" + Guid.NewGuid().ToString("N") + ":";
        var javascript = BuildReadbackJavascript(readMarker, beforeProgress);
        var payload = await cocos.InvokeJavascriptAndReadMarkerAsync(serial, readMarker, javascript, cancellationToken);
        using var document = JsonDocument.Parse(payload);
        var root = document.RootElement;
        return new HeroRecruitmentTask1002Readback(
            ReadNullableInteger(root, "progress"),
            ReadBoolean(root, "rewardClaimed"),
            ReadBoolean(root, "progressConfirmed"),
            ReadBoolean(root, "recruitWindowFound"),
            ReadBoolean(root, "freeReady"),
            ReadNullableInteger(root, "ticketCount"));
    }

    internal static string BuildJavascript(string resultMarker, int recruitMode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resultMarker);
        if (recruitMode is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(recruitMode));

        const string template = """
(() => {
    const marker = '__MARKER__';
    const recruitMode = __MODE__;
    const settleMs = 1500;
    const ui = System.get('chunks:///_virtual/UIManager.ts').UIManager;
    const win = System.get('chunks:///_virtual/UIWindowType.ts').UIWindowType;
    if (!ui || !win || !ui.instance) { console.log(marker + JSON.stringify({ error: 'UIManager unavailable' })); return; }
    const manager = ui.instance;
    const taskViewType = win.TASK_VIEW;
    const findTaskViewEntry = () => (manager._windows || []).find(entry => entry && entry.cfg && entry.cfg.id === taskViewType);
    const isViewOpen = entry => {
        const node = entry && entry.view && entry.view.node;
        return !!(node && (node.activeInHierarchy === true || node.active === true)) ||
            !!(entry && (entry.visible === true || entry.isShowing === true || entry.isOpen === true));
    };
    let taskEntry = findTaskViewEntry();
    const reusedOpenTaskView = isViewOpen(taskEntry);
    if (!reusedOpenTaskView) manager.show(taskViewType, 1);

    const emit = value => console.log(marker + JSON.stringify(value));
    const findModelTask = component => {
        const collections = [];
        if (component && component._taskResp) {
            if (component._taskResp.dailyTask) collections.push(component._taskResp.dailyTask);
            if (component._taskResp.dailyTasks) collections.push(component._taskResp.dailyTasks);
        }
        if (component && component._dailyTasks) collections.push(component._dailyTasks);
        for (const collection of collections) {
            const values = Array.isArray(collection) ? collection : [collection];
            const task = values.find(candidate => candidate && Number(candidate.id) === 1002);
            if (task) return task;
        }
        return null;
    };
    const findTaskRow = view => {
        const component = view && view._mc_daily_task;
        const rows = component && component._lst_daily_task && component._lst_daily_task._children || [];
        return rows.find(row => row && row.itemData && Number(row.itemData.id) === 1002) ||
            rows.find(row => row && row.name === '1002');
    };
    const readProgress = () => {
        const view = (findTaskViewEntry() || {}).view;
        const component = view && view._mc_daily_task;
        const row = view && findTaskRow(view);
        const model = component && findModelTask(component);
        const data = row && row.itemData ? row.itemData : model;
        return {
            progress: data && data.progress !== undefined ? Number(data.progress) : null,
            stateIndex: row && row._ctl_state ? row._ctl_state.selectedIndex : null,
            rewardClaimed: !!(row && row._ctl_state && row._ctl_state.selectedIndex === 2) ||
                !!(row && row._task && row._task.rewardClaimed === true) ||
                !!(row && row.itemData && row.itemData.rewardClaimed === true) ||
                !!(model && model.rewardClaimed === true)
        };
    };
    const readTicketCount = recruitView => {
        const resources = recruitView && recruitView._mc_res;
        const list = resources && Array.isArray(resources._resVoList) ? resources._resVoList : [];
        const rendered = resources && resources._lst_res && Array.isArray(resources._lst_res._children)
            ? resources._lst_res._children : [];
        const candidateKeys = list.map(resource => resource ? {
            id: resource.id === undefined ? null : String(resource.id),
            name: resource.name === undefined ? null : String(resource.name)
        } : null);
        for (let index = 0; index < list.length; index++) {
            const resource = list[index];
            const identifiers = resource ? [resource.id, resource.name, resource.itemName, resource._name]
                .filter(value => value !== undefined && value !== null).map(String) : [];
            // Unicode escapes keep the game resource id intact inside this C# JavaScript template.
            if (!identifiers.includes('\u62BD\u5361\u5238')) continue;
            let countText = null;
            const visit = (node, depth) => {
                if (!node || depth < 0 || countText !== null) return;
                if (node._name === 'lbl_num') countText = String(node._text ?? node.text ?? '');
                if (Array.isArray(node._children)) for (const child of node._children.slice(0, 12)) visit(child, depth - 1);
            };
            visit(rendered[index], 5);
            return {
                resourceFound: true,
                countText,
                count: /^\d+$/.test(countText || '') ? Number(countText) : null,
                candidateKeys
            };
        }
        return { resourceFound: false, countText: null, count: null, candidateKeys };
    };
    const findRecruitWindow = () => (manager._windows || []).find(entry =>
        entry && entry.cfg && entry.cfg.id === 141 && isViewOpen(entry));

    const selectDailyTabAndInspect = deadline => {
        taskEntry = findTaskViewEntry();
        const view = taskEntry && taskEntry.view;
        if (!view || typeof view._onBtnDailyTask !== 'function') {
            if (Date.now() >= deadline) { emit({ error: 'TaskView did not load', reusedOpenTaskView }); return; }
            setTimeout(() => selectDailyTabAndInspect(deadline), 100);
            return;
        }
        const dailyAvailable = !!view._isDailyOpen;
        const beforeIndex = view._ctl_panel ? view._ctl_panel.selectedIndex : -1;
        if (beforeIndex !== 1) view._onBtnDailyTask();
        setTimeout(() => {
            const selectedIndex = view._ctl_panel ? view._ctl_panel.selectedIndex : -1;
            const component = view._mc_daily_task || {};
            const row = findTaskRow(view);
            const modelTask = findModelTask(component);
            const data = row && row.itemData ? row.itemData : modelTask;
            const stateIndex = row && row._ctl_state ? row._ctl_state.selectedIndex : null;
            const progress = data && data.progress !== undefined ? Number(data.progress) : null;
            const targetProgress = data && data.targetProgress !== undefined ? Number(data.targetProgress) : null;
            const rewardClaimed = !!(row && row._ctl_state && row._ctl_state.selectedIndex === 2) ||
                !!(row && row._task && row._task.rewardClaimed === true) ||
                !!(row && row.itemData && row.itemData.rewardClaimed === true) ||
                !!(modelTask && modelTask.rewardClaimed === true);
            const needsRecruitment = progress !== null && progress < 2 && !rewardClaimed;
            const canNavigate = needsRecruitment && stateIndex === 0 && row && typeof row._onBtnOperate === 'function';
            if (!dailyAvailable || selectedIndex !== 1) {
                emit({ error: 'Daily TaskView tab was not confirmed', dailyAvailable, selectedIndex, taskId: 1002 });
                return;
            }
            if (!canNavigate) {
                emit({ dailyAvailable, selectedIndex, reusedOpenTaskView, taskId: 1002,
                    rowFound: !!row, modelFound: !!modelTask, progress, targetProgress,
                    stateIndex, rewardClaimed, needsRecruitment, navigatedToRecruitView: false });
                return;
            }

            row._onBtnOperate();
            setTimeout(() => {
                const recruitEntry = findRecruitWindow();
                const recruitView = recruitEntry && recruitEntry.view;
                const hero = recruitView && recruitView._mc_hero;
                const freeReady = !!(hero && hero._ctl_free && hero._ctl_free.selectedIndex === 1);
                const ticket = readTicketCount(recruitView);
                let drawInvoked = false;
                const drawMethods = [];
                let skipReason = null;
                const singleHandlerAvailable = !!(hero && typeof hero._onBtnSingleRecruit === 'function');
                const ticketHandlerAvailable = !!(hero && typeof hero._recruit === 'function');
                const target = targetProgress === null ? 2 : targetProgress;
                const remaining = Math.max(0, target - progress);
                const freeWillRun = freeReady && singleHandlerAvailable;
                const requiredTickets = recruitMode === 1 ? Math.max(0, remaining - (freeWillRun ? 1 : 0)) : 0;
                let currentProgress = progress;
                let currentStateIndex = stateIndex;
                let progressConfirmed = false;
                const base = { dailyAvailable, selectedIndex, reusedOpenTaskView, taskId: 1002,
                    rowFound: !!row, modelFound: !!modelTask, progress, targetProgress, stateIndex,
                    rewardClaimed, needsRecruitment, navigatedToRecruitView: true, drawMode: recruitMode,
                    freeReady, ticketCount: ticket.count, requiredTicketCount: requiredTickets,
                    ticketResourceFound: ticket.resourceFound, ticketCountText: ticket.countText,
                    ticketCandidateKeys: ticket.candidateKeys, recruitWindowFound: !!recruitEntry,
                    heroFound: !!hero, singleHandlerAvailable, ticketHandlerAvailable };
                const finish = () => emit({ ...base, drawInvoked, drawMethod: drawMethods.join(' -> ') || null,
                    skipReason, readbackProgress: currentProgress, readbackStateIndex: currentStateIndex,
                    progressConfirmed, rewardClaimedAfter: readProgress().rewardClaimed });
                const waitForProgress = (beforeProgress, callback) => {
                    const deadline = Date.now() + 12000;
                    const poll = () => {
                        const current = readProgress();
                        const increased = current.progress !== null && beforeProgress !== null && current.progress > beforeProgress;
                        if (increased || Date.now() >= deadline) {
                            callback(current, increased);
                            return;
                        }
                        setTimeout(poll, 500);
                    };
                    setTimeout(poll, 500);
                };
                const runTicketDraws = (ticketsLeft, beforeProgress) => {
                    if (beforeProgress === null || beforeProgress >= target || ticketsLeft <= 0) { finish(); return; }
                    const freeSeconds = hero && typeof hero._seconds2Free === 'function'
                        ? Number(hero._seconds2Free()) : NaN;
                    if (!Number.isFinite(freeSeconds)) { skipReason = 'FreeTimerUnknown'; finish(); return; }
                    if (freeSeconds <= 0) { skipReason = 'SharedButtonWouldChooseFree'; finish(); return; }
                    hero._onBtnSingleRecruit();
                    drawInvoked = true;
                    drawMethods.push('_onBtnSingleRecruit -> timed RECRUIT_SINGLE (free timer > 0)');
                    waitForProgress(beforeProgress, (current, increased) => {
                        currentProgress = current.progress;
                        currentStateIndex = current.stateIndex;
                        progressConfirmed = progressConfirmed || increased;
                        if (!increased) {
                            skipReason = 'TicketProgressUnknown';
                            finish();
                        } else if (current.rewardClaimed || (current.progress !== null && current.progress >= target) ||
                            recruitMode !== 1 || ticketsLeft <= 1) {
                            finish();
                        } else {
                            finish();
                        }
                    });
                };

                if (!hero) skipReason = 'RecruitViewUnavailable';
                else if (recruitMode === 0 && !freeReady) skipReason = 'FreeUnavailable';
                else if (recruitMode === 0 && !singleHandlerAvailable) skipReason = 'FreeRecruitHandlerUnavailable';
                else if (recruitMode === 1 && requiredTickets > 0 && ticket.count === null) skipReason = 'TicketCountUnknown';
                else if (recruitMode === 1 && requiredTickets > 0 && !singleHandlerAvailable) skipReason = 'SingleRecruitButtonUnavailable';
                else if (recruitMode === 1 && ticket.count < requiredTickets) skipReason = 'InsufficientRecruitTickets';
                if (skipReason !== null) { finish(); return; }

                const runFreeFirst = recruitMode === 0 || (recruitMode === 1 && freeWillRun);
                if (runFreeFirst) {
                    hero._onBtnSingleRecruit();
                    drawInvoked = true;
                    drawMethods.push('_onBtnSingleRecruit -> timed RECRUIT_FREE');
                    waitForProgress(progress, (current, increased) => {
                        currentProgress = current.progress;
                        currentStateIndex = current.stateIndex;
                        progressConfirmed = increased;
                        if (!increased) {
                            skipReason = 'FreeProgressUnknown';
                            finish();
                        } else if (current.rewardClaimed || (current.progress !== null && current.progress >= target) ||
                            recruitMode === 0) {
                            finish();
                        } else {
                            finish();
                        }
                    });
                } else {
                    runTicketDraws(requiredTickets, progress);
                }
            }, settleMs + 500);
        }, settleMs);
    };
    setTimeout(() => selectDailyTabAndInspect(Date.now() + 10000), 100);
})();
""";
        return template
            .Replace("__MARKER__", resultMarker, StringComparison.Ordinal)
            .Replace("__MODE__", recruitMode.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    private static string BuildReadbackJavascript(string resultMarker, int beforeProgress)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resultMarker);
        const string template = """
(() => {
    const marker = '__MARKER__';
    const before = __BEFORE__;
    const ui = System.get('chunks:///_virtual/UIManager.ts').UIManager;
    const win = System.get('chunks:///_virtual/UIWindowType.ts').UIWindowType;
    const emit = value => console.log(marker + JSON.stringify(value));
    if (!ui || !win || !ui.instance) { emit({ error: 'UIManager unavailable' }); return; }
    const manager = ui.instance;
    const isOpen = entry => {
        const node = entry && entry.view && entry.view.node;
        return !!(node && (node.activeInHierarchy === true || node.active === true)) ||
            !!(entry && (entry.visible === true || entry.isShowing === true || entry.isOpen === true));
    };
    const read = () => {
        const taskEntry = (manager._windows || []).find(entry => entry && entry.cfg && entry.cfg.id === win.TASK_VIEW);
        const view = taskEntry && taskEntry.view;
        const component = view && view._mc_daily_task;
        const rows = component && component._lst_daily_task && component._lst_daily_task._children || [];
        const row = rows.find(item => item && item.itemData && Number(item.itemData.id) === 1002) ||
            rows.find(item => item && item.name === '1002');
        const collections = [];
        if (component && component._taskResp) {
            if (component._taskResp.dailyTask) collections.push(component._taskResp.dailyTask);
            if (component._taskResp.dailyTasks) collections.push(component._taskResp.dailyTasks);
        }
        if (component && component._dailyTasks) collections.push(component._dailyTasks);
        let model = null;
        for (const collection of collections) {
            const values = Array.isArray(collection) ? collection : [collection];
            model = values.find(item => item && Number(item.id) === 1002) || null;
            if (model) break;
        }
        const data = row && row.itemData ? row.itemData : model;
        const recruit = (manager._windows || []).find(entry => entry && entry.cfg && entry.cfg.id === 141 && isOpen(entry));
        const recruitView = recruit && recruit.view;
        const hero = recruitView && recruitView._mc_hero;
        const resources = recruitView && recruitView._mc_res;
        const resourceList = resources && Array.isArray(resources._resVoList) ? resources._resVoList : [];
        const rendered = resources && resources._lst_res && Array.isArray(resources._lst_res._children)
            ? resources._lst_res._children : [];
        let ticketCount = null;
        const ticketId = String.fromCharCode(0x62BD, 0x5361, 0x5238);
        for (let index = 0; index < resourceList.length; index++) {
            const resource = resourceList[index];
            const ids = resource ? [resource.id, resource.name, resource.itemName, resource._name]
                .filter(value => value !== undefined && value !== null).map(String) : [];
            if (!ids.includes(ticketId)) continue;
            let text = null;
            const visit = (node, depth) => {
                if (!node || depth < 0 || text !== null) return;
                if (node._name === 'lbl_num') text = String(node._text ?? node.text ?? '');
                if (Array.isArray(node._children)) for (const child of node._children.slice(0, 12)) visit(child, depth - 1);
            };
            visit(rendered[index], 5);
            if (/^\d+$/.test(text || '')) ticketCount = Number(text);
            break;
        }
        const progress = data && data.progress !== undefined ? Number(data.progress) : null;
        const rewardClaimed = !!(row && row._ctl_state && row._ctl_state.selectedIndex === 2) ||
            !!(row && row._task && row._task.rewardClaimed === true) ||
            !!(row && row.itemData && row.itemData.rewardClaimed === true) || !!(model && model.rewardClaimed === true);
        return { progress, rewardClaimed, recruitWindowFound: !!recruitView,
            freeReady: !!(hero && hero._ctl_free && hero._ctl_free.selectedIndex === 1), ticketCount };
    };
    const deadline = Date.now() + 12000;
    const poll = () => {
        const state = read();
        const progressConfirmed = state.progress !== null && state.progress > before;
        if (progressConfirmed || state.rewardClaimed || Date.now() >= deadline) {
            emit({ ...state, progressConfirmed });
            return;
        }
        setTimeout(poll, 500);
    };
    setTimeout(poll, 250);
})();
""";
        return template
            .Replace("__MARKER__", resultMarker, StringComparison.Ordinal)
            .Replace("__BEFORE__", beforeProgress.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    private static HeroRecruitmentTask1002Result ParseResult(string payload)
    {
        using var document = JsonDocument.Parse(payload);
        var root = document.RootElement;
        return new HeroRecruitmentTask1002Result(
            ReadBoolean(root, "dailyAvailable"),
            ReadInteger(root, "selectedIndex"),
            ReadBoolean(root, "reusedOpenTaskView"),
            ReadBoolean(root, "rowFound"),
            ReadBoolean(root, "modelFound"),
            ReadNullableInteger(root, "progress"),
            ReadNullableInteger(root, "targetProgress"),
            ReadNullableInteger(root, "stateIndex"),
            ReadBoolean(root, "rewardClaimed"),
            ReadBoolean(root, "needsRecruitment"),
            ReadBoolean(root, "navigatedToRecruitView"),
            ReadInteger(root, "drawMode", -1),
            ReadBoolean(root, "drawInvoked"),
            ReadBoolean(root, "progressConfirmed"),
            ReadNullableInteger(root, "readbackProgress"),
            ReadBoolean(root, "freeReady"),
            ReadNullableInteger(root, "ticketCount"),
            ReadInteger(root, "requiredTicketCount", -1),
            ReadString(root, "skipReason"),
            ReadString(root, "error"),
            ReadBoolean(root, "recruitWindowFound"),
            ReadBoolean(root, "heroFound"),
            ReadBoolean(root, "singleHandlerAvailable"),
            ReadBoolean(root, "ticketHandlerAvailable"),
            ReadBoolean(root, "ticketResourceFound"),
            ReadString(root, "ticketCountText"),
            ReadString(root, "drawMethod"),
            ReadRawJson(root, "ticketCandidateKeys"));
    }

    private static string FormatResult(HeroRecruitmentTask1002Result result, bool useFreeAttempt)
    {
        var modeText = useFreeAttempt ? "miễn phí (mode 0)" : "bằng thẻ (mode 1)";
        var debug = $"debug: mode={modeText}; task={FormatProgress(result.Progress)}/2, state={result.StateIndex?.ToString(CultureInfo.InvariantCulture) ?? "?"}; " +
            $"route={(result.NavigatedToRecruitView ? "đã tới màn Chiêu Mộ" : "chưa tới màn Chiêu Mộ")}; " +
            $"window={result.RecruitWindowFound}, hero={result.HeroFound}; " +
            $"freeReady={result.FreeReady}; " +
            $"ticketResource={result.TicketResourceFound}, ticketText='{result.TicketCountText ?? "?"}', tickets={result.TicketCount?.ToString(CultureInfo.InvariantCulture) ?? "?"}, requiredTickets={result.RequiredTicketCount}; " +
            $"ticketKeys={result.TicketCandidateKeys ?? "[]"}; " +
            $"singleButtonHandler={result.SingleHandlerAvailable}, internalRecruit={result.TicketHandlerAvailable}; " +
            $"called={result.DrawInvoked}, method={result.DrawMethod ?? "none"}, skip={result.SkipReason ?? "none"}";

        if (!string.IsNullOrWhiteSpace(result.Error))
            return $"Chiêu Mộ Anh Hùng: lỗi đọc trạng thái ({result.Error}).\n{debug}";
        if (!result.DailyAvailable || result.SelectedIndex != 1)
            return $"Chiêu Mộ Anh Hùng: TaskView chưa xác nhận tab nhiệm vụ ngày.\n{debug}";
        if (!result.RowFound && !result.ModelFound)
            return $"Chiêu Mộ Anh Hùng: game chưa trả row/model task 1002.\n{debug}";
        if (result.RewardClaimed || result.Progress is >= 2)
            return $"Chiêu Mộ Anh Hùng: task 1002 đã đủ 2/2, bỏ qua.\n{debug}";
        if (!result.NeedsRecruitment)
            return $"Chiêu Mộ Anh Hùng: chưa xác định được tiến độ task 1002.\n{debug}";
        if (!result.NavigatedToRecruitView)
            return $"Chiêu Mộ Anh Hùng: task chưa vào state điều hướng.\n{debug}";
        if (!result.DrawInvoked)
            return $"Chiêu Mộ Anh Hùng: đã vào màn quay nhưng bỏ qua; tiến độ {FormatProgress(result.Progress)}/2.\n{debug}";

        var actionText = result.ProgressConfirmed
            ? $"đã quay {modeText}; tiến độ {FormatProgress(result.ReadbackProgress)}/2"
            : $"đã gọi lượt quay {modeText}; game chưa xác nhận tiến độ";
        return $"Chiêu Mộ Anh Hùng: {actionText}.\n{debug}; readback={FormatProgress(result.ReadbackProgress)}/2, confirmed={result.ProgressConfirmed}";
    }

    private static bool ReadBoolean(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    private static int ReadInteger(JsonElement root, string name, int fallback = 0) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)
            ? number
            : fallback;

    private static int? ReadNullableInteger(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)
            ? number
            : null;

    private static string? ReadString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string? ReadRawJson(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) ? value.GetRawText() : null;

    private static string FormatProgress(int? progress) => progress?.ToString(CultureInfo.InvariantCulture) ?? "?";

    private sealed record HeroRecruitmentTask1002Readback(
        int? Progress,
        bool RewardClaimed,
        bool ProgressConfirmed,
        bool RecruitWindowFound,
        bool FreeReady,
        int? TicketCount);

    private sealed record HeroRecruitmentTask1002Result(
        bool DailyAvailable,
        int SelectedIndex,
        bool ReusedOpenTaskView,
        bool RowFound,
        bool ModelFound,
        int? Progress,
        int? TargetProgress,
        int? StateIndex,
        bool RewardClaimed,
        bool NeedsRecruitment,
        bool NavigatedToRecruitView,
        int DrawMode,
        bool DrawInvoked,
        bool ProgressConfirmed,
        int? ReadbackProgress,
        bool FreeReady,
        int? TicketCount,
        int RequiredTicketCount,
        string? SkipReason,
        string? Error,
        bool RecruitWindowFound,
        bool HeroFound,
        bool SingleHandlerAvailable,
        bool TicketHandlerAvailable,
        bool TicketResourceFound,
        string? TicketCountText,
        string? DrawMethod,
        string? TicketCandidateKeys);
}
