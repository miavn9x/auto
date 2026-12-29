# Cocos probe for daily task 1002. A chosen mode may execute one draw; no reward is claimed.

param(
    [string]$Serial = '',
    [switch]$NavigateToRecruitView,
    [switch]$NoNavigateToRecruitView,
    [switch]$VerboseInspect,
    [switch]$DryRun,
    [ValidateRange(-1, 1)]
    [int]$RecruitMode = -1,
    [ValidateRange(500, 10000)]
    [int]$UiSettleMilliseconds = 1500
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$OutputEncoding = [System.Text.UTF8Encoding]::new($false)

if ($RecruitMode -lt 0) {
    do {
        $modeInput = Read-Host 'Chọn mode: 0 = quay 1 lượt miễn phí, 1 = quay 1 lượt bằng thẻ'
        if ($modeInput -notmatch '^[01]$') {
            Write-Host 'Chỉ nhập 0 hoặc 1.'
        }
    } while ($modeInput -notmatch '^[01]$')
    $RecruitMode = [int]$modeInput
}

$package = 'com.thegioinuoc.vn'
$adb = 'C:\Program Files (x86)\Android\android-sdk\platform-tools\adb.exe'
$javaCommand = Get-Command java.exe -ErrorAction SilentlyContinue
$javacCommand = Get-Command javac.exe -ErrorAction SilentlyContinue
$helperSource = Join-Path $PSScriptRoot 'CocosGameThreadInvoke.java'

if (-not (Test-Path -LiteralPath $adb)) {
    throw "Không tìm thấy Android SDK ADB tại: $adb"
}
if (-not $javaCommand -or -not $javacCommand) {
    throw 'Cần JDK có java.exe, javac.exe và module jdk.jdi trong PATH.'
}
if (-not (Test-Path -LiteralPath $helperSource)) {
    throw "Thiếu JDI helper: $helperSource"
}

$devices = & $adb devices
if ($LASTEXITCODE -ne 0) { throw 'ADB không liệt kê được thiết bị.' }
$onlineSerials = @(
    foreach ($line in $devices) {
        if ($line -match '^\s*([^\s]+)\s+device(?:\s|$)') { $Matches[1] }
    }
)
if ([string]::IsNullOrWhiteSpace($Serial)) {
    # User's requested 5656 endpoint is not exposed by ADB; the matching running
    # BlueStacks instance is 5665. Prefer it when the caller omits -Serial.
    $preferredSerial = '127.0.0.1:5665'
    if ($onlineSerials -contains $preferredSerial) {
        $preferredPid = & $adb -s $preferredSerial shell pidof $package
        if ($LASTEXITCODE -eq 0 -and $preferredPid) {
            $Serial = $preferredSerial
            Write-Host "Tự chọn serial game theo yêu cầu: $Serial"
        }
    }
    if ([string]::IsNullOrWhiteSpace($Serial)) {
        $gameSerials = @(
            foreach ($candidate in $onlineSerials) {
                $candidatePid = & $adb -s $candidate shell pidof $package
                if ($LASTEXITCODE -eq 0 -and $candidatePid) { $candidate }
            }
        )
        if ($gameSerials.Count -eq 1) {
            $Serial = $gameSerials[0]
            Write-Host "Tự chọn serial duy nhất đang chạy game: $Serial"
        }
        else {
            throw "Không xác định được duy nhất thiết bị game. Serial đang chạy game: $($gameSerials -join ', '). Hãy truyền -Serial rõ ràng."
        }
    }
}
if ($onlineSerials -notcontains $Serial) { throw "Thiết bị $Serial chưa online qua ADB." }

$pidOutput = & $adb -s $Serial shell pidof $package
if ($LASTEXITCODE -ne 0 -or -not $pidOutput) {
    throw "Không tìm thấy process đang chạy của $package. Hãy mở game trước."
}
$gamePid = ([string]$pidOutput).Trim().Split(' ')[0]
if ($gamePid -notmatch '^\d+$') { throw "PID game không hợp lệ: $pidOutput" }

$temporaryBuild = Join-Path $env:TEMP ("autodock-cocos-task1002-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temporaryBuild | Out-Null
$forwardPort = $null
$javaProcess = $null

try {
    Write-Host 'Biên dịch JDI helper...'
    & $javacCommand.Source --add-modules jdk.jdi -d $temporaryBuild $helperSource
    if ($LASTEXITCODE -ne 0) { throw 'Không biên dịch được JDI helper.' }

    $forwardOutput = & $adb -s $Serial forward 'tcp:0' "jdwp:$gamePid"
    if ($LASTEXITCODE -ne 0 -or ([string]$forwardOutput).Trim() -notmatch '^\d+$') {
        throw 'Không tạo được ADB JDWP forward tới game process.'
    }
    $forwardPort = ([string]$forwardOutput).Trim()

    $requestId = [guid]::NewGuid().ToString('N')
    $resultMarker = "AUTODOCK_DAILY_TASK_1002:${requestId}:"
    $navigateValue = if ($NoNavigateToRecruitView) { 'false' } else { 'true' }

$javascriptTemplate = @'
(() => {
    if (typeof System === 'undefined' || typeof System.get !== 'function') throw new Error('Cocos module registry unavailable');
    const ui = System.get('chunks:///_virtual/UIManager.ts').UIManager;
    const win = System.get('chunks:///_virtual/UIWindowType.ts').UIWindowType;
    if (!ui || !win || !ui.instance || typeof ui.instance.show !== 'function') throw new Error('UIManager unavailable');
    const manager = ui.instance;
    const taskViewType = win.TASK_VIEW;
    const navigateToRecruitView = __NAVIGATE__;
    const recruitMode = __RECRUIT_MODE__;
    const drawEnabled = __DRAW_ENABLED__;
    const resultMarker = '__MARKER__';
    const findTaskViewEntry = () => (manager._windows || []).find(candidate => candidate && candidate.cfg && candidate.cfg.id === taskViewType);
    const isViewOpen = entry => {
        const view = entry && entry.view;
        const node = view && view.node;
        return !!(node && (node.activeInHierarchy === true || node.active === true)) ||
            !!(entry && (entry.visible === true || entry.isShowing === true || entry.isOpen === true));
    };
    const settleMs = __SETTLE_MS__;
    let taskViewEntry = findTaskViewEntry();
    const reusedOpenTaskView = isViewOpen(taskViewEntry);
    if (!reusedOpenTaskView) manager.show(taskViewType, 1);

    const findModelTask = (component, taskId) => {
        const collections = [];
        if (component && component._taskResp) {
            if (component._taskResp.dailyTask) collections.push(component._taskResp.dailyTask);
            if (component._taskResp.dailyTasks) collections.push(component._taskResp.dailyTasks);
        }
        if (component && component._dailyTasks) collections.push(component._dailyTasks);
        for (const collection of collections) {
            const candidates = Array.isArray(collection) ? collection : [collection];
            const task = candidates.find(candidate => candidate && Number(candidate.id) === taskId);
            if (task) return task;
        }
        return null;
    };
    const inspectRecruitWindows = () => {
        const entries = manager._windows || [];
        return entries
            .filter(entry => isViewOpen(entry))
            .map(entry => {
                const view = entry.view;
                const instanceKeys = view ? Object.keys(view) : [];
                const proto = view ? Object.getPrototypeOf(view) : null;
                const prototypeKeys = proto ? Object.getOwnPropertyNames(proto).filter(name => name !== 'constructor') : [];
                const match = name => /(recruit|summon|draw|ticket|free|once|ten|times)/i.test(name);
                const readScalar = (object, key) => {
                    try {
                        const value = object && object[key];
                        return ['string', 'number', 'boolean'].includes(typeof value) ? value : undefined;
                    } catch (_) { return undefined; }
                };
                const collectLabels = (root, depth) => {
                    const found = [];
                    const visit = (node, remaining) => {
                        if (!node || remaining < 0 || found.length >= 18) return;
                        let children = [];
                        let components = [];
                        try { children = node.children || []; } catch (_) { }
                        try { components = node._components || node.components || []; } catch (_) { }
                        for (const component of Array.from(components).slice(0, 12)) {
                            const value = readScalar(component, '_string') ?? readScalar(component, 'string') ??
                                readScalar(component, '_text') ?? readScalar(component, 'text');
                            if (typeof value === 'string' && value.trim()) {
                                found.push({ node: readScalar(node, 'name') || null, text: value.replace(/<[^>]*>/g, '').slice(0, 80) });
                            }
                        }
                        for (const child of Array.from(children).slice(0, 40)) visit(child, remaining - 1);
                    };
                    visit(root, depth);
                    return found;
                };
                const scanControls = root => {
                    const found = [];
                    const visit = (node, depth) => {
                        if (!node || depth < 0 || found.length >= 24) return;
                        let children = [];
                        try { children = node.children || []; } catch (_) { }
                        const name = readScalar(node, 'name') || null;
                        if (/^(mc_btn_recruit_(10|free|1)|g_free|lbl_time2Free)$/i.test(name || '')) {
                            found.push({ name, active: readScalar(node, 'activeInHierarchy'), labels: collectLabels(node, 2).map(item => item.text).slice(0, 3) });
                        }
                        for (const child of Array.from(children).slice(0, 50)) visit(child, depth - 1);
                    };
                    visit(root, 7);
                    return found;
                };
                const briefObject = object => {
                    if (!object) return null;
                    const keys = Object.keys(object);
                    const proto = Object.getPrototypeOf(object);
                    const methods = proto ? Object.getOwnPropertyNames(proto).filter(key => key !== 'constructor' && typeof object[key] === 'function') : [];
                    const scalarHints = {};
                    for (const key of keys) {
                        if (/(count|num|free|times|ticket|item|resource|price|amount|progress)/i.test(key)) {
                            const value = readScalar(object, key);
                            if (value !== undefined) scalarHints[key] = value;
                        }
                    }
                    const children = [];
                    try {
                        const count = readScalar(object, 'numChildren');
                        if (typeof count === 'number' && typeof object.getChildAt === 'function') {
                            for (let index = 0; index < Math.min(count, 8); index++) {
                                const child = object.getChildAt(index);
                                if (child) children.push({
                                    name: readScalar(child, 'name'),
                                    text: readScalar(child, 'text') ?? readScalar(child, 'title'),
                                    fields: Object.keys(child).filter(key => /(count|num|item|resource|text|title|value)/i.test(key)).slice(0, 12)
                                });
                            }
                        }
                    } catch (_) { }
                    return { type: object.constructor ? object.constructor.name : null, fields: keys.slice(0, 48), methods: methods.filter(key => /(recruit|buy|draw|free|ticket|item|data|count|child)/i.test(key)).slice(0, 24), scalarHints, children };
                };
                const summarizeResourceData = value => {
                    const list = Array.isArray(value) ? value : value && Array.isArray(value.items) ? value.items : [];
                    return list.slice(0, 8).map(item => {
                        const result = { type: item && item.constructor ? item.constructor.name : null };
                        for (const key of Object.keys(item || {})) {
                            if (/(id|item|resource|count|num|value|amount|price|text|name)/i.test(key)) {
                                const scalar = readScalar(item, key);
                                if (scalar !== undefined) result[key] = scalar;
                            }
                        }
                        return result;
                    });
                };
                const summarizeFgui = (object, depth) => {
                    if (!object || depth < 0) return null;
                    const keys = Object.keys(object);
                    const values = {};
                    for (const key of keys) {
                        if (/(name|text|title|count|num|value|amount|item|resource|price|id)/i.test(key)) {
                            const scalar = readScalar(object, key);
                            if (scalar !== undefined) values[key] = typeof scalar === 'string' ? scalar.slice(0, 80) : scalar;
                        }
                    }
                    let children = [];
                    try {
                        if (Array.isArray(object._children)) children = object._children.slice(0, 6);
                        else {
                            const count = readScalar(object, 'numChildren');
                            if (typeof count === 'number' && typeof object.getChildAt === 'function') {
                                for (let index = 0; index < Math.min(count, 6); index++) children.push(object.getChildAt(index));
                            }
                        }
                    } catch (_) { }
                    return {
                        type: object.constructor ? object.constructor.name : null,
                        name: readScalar(object, '_name') ?? readScalar(object, 'name'),
                        fields: keys.filter(key => /(name|text|title|count|num|value|amount|item|resource|price|id)/i.test(key)).slice(0, 18),
                        values,
                        children: depth > 0 ? children.map(child => summarizeFgui(child, depth - 1)).filter(Boolean) : []
                    };
                };
                const resourceBalances = view && view._mc_res ?
                    (Array.isArray(view._mc_res._resVoList) ? view._mc_res._resVoList : []).slice(0, 8).map((resource, index) => {
                        const rendered = view._mc_res._lst_res && Array.isArray(view._mc_res._lst_res._children) ? view._mc_res._lst_res._children[index] : null;
                        let countText = null;
                        const findCount = (object, depth) => {
                            if (!object || depth < 0 || countText !== null) return;
                            if (readScalar(object, '_name') === 'lbl_num') {
                                const value = readScalar(object, '_text') ?? readScalar(object, 'text');
                                if (value !== undefined) countText = String(value);
                            }
                            if (Array.isArray(object._children)) for (const child of object._children.slice(0, 12)) findCount(child, depth - 1);
                        };
                        findCount(rendered, 5);
                        return { id: readScalar(resource, 'id') ?? readScalar(resource, 'name'), countText };
                    }) : [];
                const timesLabel = view && view._lbl_times;
                const timesLabelValues = timesLabel ? {
                    string: readScalar(timesLabel, 'string'),
                    text: readScalar(timesLabel, 'text'),
                    nodeName: timesLabel.node ? readScalar(timesLabel.node, 'name') : null
                } : null;
                const recruitView = prototypeKeys.some(match) || instanceKeys.some(match);
                const methodSource = {};
                for (const methodName of ['_switchHeroRecruit', '_onBtnBuyHeroRecruit', '_onBtnAdRecruit']) {
                    try {
                        const method = view && view[methodName];
                        if (typeof method === 'function') methodSource[methodName] = Function.prototype.toString.call(method).replace(/\s+/g, ' ').slice(0, 200);
                    } catch (_) { }
                }
                const heroMethodSource = {};
                for (const methodName of ['_onBtnSingleRecruit', '_onBtnBatchRecruit', '_recruit', '_refreshRecruitBtn', '_refreshRecruitCost', '_refreshTime2Free', '_seconds2Free', 'recruitAdv']) {
                    try {
                        const method = view && view._mc_hero && view._mc_hero[methodName];
                        const sourceLimit = methodName === '_recruit' ? 5000 : 400;
                        if (typeof method === 'function') heroMethodSource[methodName] = Function.prototype.toString.call(method).replace(/\s+/g, ' ').slice(0, sourceLimit);
                    } catch (_) { }
                }
                return {
                    windowId: entry.cfg ? entry.cfg.id : null,
                    viewType: view && view.constructor ? view.constructor.name : null,
                    matchingFields: instanceKeys.filter(match).slice(0, 80),
                    matchingMethods: prototypeKeys.filter(match).slice(0, 80),
                    timesLabelValues,
                    methodSource: recruitView ? methodSource : {},
                    heroMethodSource: recruitView ? heroMethodSource : {},
                    heroPanel: recruitView ? briefObject(view._mc_hero) : null,
                    heroState: recruitView && view._mc_hero ? {
                        freeControlIndex: view._mc_hero._ctl_free ? readScalar(view._mc_hero._ctl_free, 'selectedIndex') : null,
                        freeTimerText: view._mc_hero._lbl_time2Free ? readScalar(view._mc_hero._lbl_time2Free, 'text') : null,
                        freeEndTimeSeconds: view._mc_hero._recruitData ? readScalar(view._mc_hero._recruitData, 'freeEndTimeSeconds') : null
                    } : null,
                    resourcePanel: recruitView ? briefObject(view._mc_res) : null,
                    resourceData: recruitView && view._mc_res ? summarizeResourceData(view._mc_res._resVoList) : [],
                    resourceBalances: recruitView ? resourceBalances : [],
                    renderedResourceItems: recruitView && view._mc_res && view._mc_res._lst_res ?
                        summarizeFgui(view._mc_res._lst_res, 3) : [],
                    resourceLabels: recruitView && view && view._mc_res && view._mc_res.node ? collectLabels(view._mc_res.node, 4) : [],
                    controls: recruitView && view && view._mc_hero && view._mc_hero.node ? scanControls(view._mc_hero.node) : []
                };
            })
            .filter(item => item.matchingFields.length > 0 || item.matchingMethods.length > 0);
    };
    const finish = payload => {
        const json = JSON.stringify(payload);
        const chunkSize = 700;
        const partCount = Math.max(1, Math.ceil(json.length / chunkSize));
        for (let index = 0; index < partCount; index++) {
            console.log(resultMarker + 'PART:' + (index + 1) + '/' + partCount + ':' + json.slice(index * chunkSize, (index + 1) * chunkSize));
        }
    };
    const readTask1002Progress = () => {
        const currentView = (findTaskViewEntry() || {}).view;
        const currentComponent = currentView && currentView._mc_daily_task ? currentView._mc_daily_task : {};
        const currentRows = currentComponent._lst_daily_task && currentComponent._lst_daily_task._children ? currentComponent._lst_daily_task._children : [];
        const currentRow = currentRows.find(candidate => candidate && candidate.itemData && Number(candidate.itemData.id) === 1002) ||
            currentRows.find(candidate => candidate && candidate.name === '1002');
        const currentModel = findModelTask(currentComponent, 1002);
        const currentData = currentRow && currentRow.itemData ? currentRow.itemData : currentModel;
        return {
            progress: currentData && currentData.progress !== undefined ? Number(currentData.progress) : null,
            stateIndex: currentRow && currentRow._ctl_state ? currentRow._ctl_state.selectedIndex : null,
            rewardClaimed: !!(currentRow && currentRow.itemData && currentRow.itemData.rewardClaimed === true) ||
                !!(currentModel && currentModel.rewardClaimed === true)
        };
    };
    const selectDailyTabAndInspect = deadline => {
        taskViewEntry = findTaskViewEntry();
        const view = taskViewEntry && taskViewEntry.view;
        if (!view || typeof view._onBtnDailyTask !== 'function') {
            if (Date.now() >= deadline) {
                finish({ error: 'TaskView did not load', reusedOpenTaskView });
                return;
            }
            setTimeout(() => selectDailyTabAndInspect(deadline), 100);
            return;
        }

        const beforeIndex = view._ctl_panel ? view._ctl_panel.selectedIndex : -1;
        const dailyAvailable = !!view._isDailyOpen;
        if (beforeIndex !== 1) view._onBtnDailyTask();
        setTimeout(() => {
            const selectedIndex = view._ctl_panel ? view._ctl_panel.selectedIndex : -1;
            const component = view._mc_daily_task || {};
            const list = component._lst_daily_task;
            const rows = list && list._children ? list._children : [];
            const row = rows.find(candidate => candidate && candidate.itemData && Number(candidate.itemData.id) === 1002) ||
                rows.find(candidate => candidate && candidate.name === '1002');
            const modelTask = findModelTask(component, 1002);
            const data = row && row.itemData ? row.itemData : modelTask;
            const stateIndex = row && row._ctl_state ? row._ctl_state.selectedIndex : null;
            const progress = data && data.progress !== undefined ? Number(data.progress) : null;
            const targetProgress = data && data.targetProgress !== undefined ? Number(data.targetProgress) : null;
            const rewardClaimed = !!(row && row._ctl_state && row._ctl_state.selectedIndex === 2) ||
                !!(row && row._task && row._task.rewardClaimed === true) ||
                !!(row && row.itemData && row.itemData.rewardClaimed === true) ||
                !!(modelTask && modelTask.rewardClaimed === true);
            const needsRecruitment = progress !== null && progress < 2 && !rewardClaimed;
            const canNavigate = navigateToRecruitView && needsRecruitment && stateIndex === 0 &&
                row && typeof row._onBtnOperate === 'function';

            if (canNavigate) {
                // The state-0 task row routes to HeroRecruit. The selected mode may then invoke one single draw.
                row._onBtnOperate();
                setTimeout(() => {
                    const activeRecruitWindows = inspectRecruitWindows();
                    const recruitSnapshot = activeRecruitWindows.find(candidate => candidate.windowId === 141);
                    const recruitEntry = (manager._windows || []).find(candidate => candidate && candidate.cfg && candidate.cfg.id === 141 && isViewOpen(candidate));
                    const hero = recruitEntry && recruitEntry.view ? recruitEntry.view._mc_hero : null;
                    const freeReady = !!(recruitSnapshot && recruitSnapshot.heroState && recruitSnapshot.heroState.freeControlIndex === 1);
                    const ticket = recruitSnapshot && recruitSnapshot.resourceBalances ? recruitSnapshot.resourceBalances.find(candidate => candidate.id === '抽卡券') : null;
                    const ticketCount = ticket && /^\d+$/.test(ticket.countText || '') ? Number(ticket.countText) : null;
                    let drawInvoked = false;
                    let drawMethod = null;
                    let skipReason = null;
                    if (!drawEnabled) {
                        skipReason = 'DryRun';
                    } else if (!hero) {
                        skipReason = 'RecruitViewUnavailable';
                    } else if (recruitMode === 0) {
                        if (freeReady && typeof hero._onBtnSingleRecruit === 'function') {
                            hero._onBtnSingleRecruit();
                            drawInvoked = true;
                            drawMethod = '_onBtnSingleRecruit -> timed RECRUIT_FREE';
                        } else {
                            skipReason = 'FreeUnavailable';
                        }
                    } else if (recruitMode === 1) {
                        if (ticketCount !== null && ticketCount >= 1 && typeof hero._recruit === 'function') {
                            hero._onBtnSingleRecruit();
                            drawInvoked = true;
                            drawMethod = '_onBtnSingleRecruit -> timed RECRUIT_SINGLE';
                        } else {
                            skipReason = ticketCount === null ? 'TicketCountUnknown' : 'InsufficientRecruitTickets';
                        }
                    }

                    const base = {
                        dailyAvailable, selectedIndex, reusedOpenTaskView, taskId: 1002,
                        rowFound: !!row, modelFound: !!modelTask, progress, targetProgress,
                        stateIndex, rewardClaimed, needsRecruitment, navigatedToRecruitView: true,
                        drawMode: recruitMode, drawInvoked, drawMethod, skipReason, activeRecruitWindows
                    };
                    if (!drawInvoked) {
                        finish(base);
                        return;
                    }
                    const readbackDeadline = Date.now() + 12000;
                    const checkReadback = () => {
                        const current = readTask1002Progress();
                        if ((current.progress !== null && progress !== null && current.progress > progress) || Date.now() >= readbackDeadline) {
                            finish({ ...base, readbackProgress: current.progress, readbackStateIndex: current.stateIndex,
                                progressConfirmed: current.progress !== null && progress !== null && current.progress > progress,
                                rewardClaimedAfter: current.rewardClaimed });
                            return;
                        }
                        setTimeout(checkReadback, 500);
                    };
                    setTimeout(checkReadback, 500);
                }, settleMs + 500);
                return;
            }

            finish({
                dailyAvailable,
                selectedIndex,
                reusedOpenTaskView,
                taskId: 1002,
                rowFound: !!row,
                modelFound: !!modelTask,
                progress,
                targetProgress,
                stateIndex,
                rewardClaimed,
                needsRecruitment,
                navigatedToRecruitView: false,
                activeRecruitWindows: inspectRecruitWindows()
            });
        }, settleMs);
    };
    setTimeout(() => selectDailyTabAndInspect(Date.now() + 10000), 100);
})();
'@
    $drawEnabledValue = if ($DryRun) { 'false' } else { 'true' }
    $javascript = $javascriptTemplate.Replace('__NAVIGATE__', $navigateValue).Replace('__RECRUIT_MODE__', [string]$RecruitMode).Replace('__DRAW_ENABLED__', $drawEnabledValue).Replace('__MARKER__', $resultMarker).Replace('__SETTLE_MS__', [string]$UiSettleMilliseconds)

    Write-Host "Game PID: $gamePid"
    if ($navigateValue) {
        if ($DryRun) {
            Write-Host "Chờ $UiSettleMilliseconds ms cho TaskView tải; dry-run nên không bấm quay."
        } else {
            Write-Host "Chờ $UiSettleMilliseconds ms cho TaskView tải; mode 0/1 sẽ thử đúng một lượt nếu điều kiện tài nguyên đạt."
        }
    } else {
        Write-Host 'Chỉ đọc task 1002; không điều hướng, không bấm quay và không nhận thưởng.'
    }

    $startInfo = [Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = $javaCommand.Source
    $startInfo.Arguments = '--add-modules jdk.jdi -cp "' + $temporaryBuild + '" CocosGameThreadInvoke ' + $forwardPort + ' "' + $javascript.Replace('"', '\"') + '"'
    $startInfo.UseShellExecute = $false
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true

    $javaProcess = [Diagnostics.Process]::new()
    $javaProcess.StartInfo = $startInfo
    if (-not $javaProcess.Start()) { throw 'Không khởi chạy được JDI helper.' }
    $stdoutTask = $javaProcess.StandardOutput.ReadToEndAsync()
    $stderrTask = $javaProcess.StandardError.ReadToEndAsync()
    if (-not $javaProcess.WaitForExit(15000)) {
        try { $javaProcess.Kill() } catch { }
        $javaProcess.WaitForExit()
        throw 'JDI helper quá giới hạn 15 giây; đã dừng helper để tránh treo terminal.'
    }
    $javaProcess.WaitForExit()
    $helperOutput = $stdoutTask.Result
    $helperError = $stderrTask.Result
    if ($helperOutput) { Write-Host $helperOutput.TrimEnd() }
    if ($helperError) { Write-Host $helperError.TrimEnd() }
    if ($javaProcess.ExitCode -ne 0) {
        if ($helperError -match 'ALREADY_INVOKING|Unexpected JDWP Error: 502') {
            throw 'Android ART còn một JDI invocation trước chưa hoàn tất (JDWP 502). Đóng rồi mở lại game để giải phóng trạng thái debugger trước khi chạy probe tiếp.'
        }
        throw 'Gọi JavaScript qua Cocos game thread thất bại.'
    }

    $waitDeadline = [DateTime]::UtcNow.AddSeconds(12)
    $selectionOutput = @()
    do {
        $logLines = & $adb -s $Serial logcat -d -t 2000 -s 'Cocos:D' '*:S'
        $selectionOutput = @($logLines | Select-String -SimpleMatch $resultMarker)
        if ($selectionOutput.Count -gt 0) { break }
        Start-Sleep -Milliseconds 250
    } while ([DateTime]::UtcNow -lt $waitDeadline)

    if ($selectionOutput.Count -eq 0) { throw 'Không thấy marker kết quả task 1002 trong logcat.' }
    $payloadParts = @(
        foreach ($match in $selectionOutput) {
            $markerIndex = $match.Line.IndexOf($resultMarker, [StringComparison]::Ordinal)
            $partText = $match.Line.Substring($markerIndex + $resultMarker.Length)
            if ($partText -match '^PART:(\d+)/(\d+):(.*)$') {
                [pscustomobject]@{ Index = [int]$Matches[1]; Count = [int]$Matches[2]; Text = $Matches[3] }
            }
        }
    )
    if ($payloadParts.Count -eq 0 -or $payloadParts.Count -ne $payloadParts[0].Count) {
        throw "Kết quả Cocos bị thiếu mảnh JSON ($($payloadParts.Count)/$($payloadParts[0].Count)); tăng độ ổn định rồi chạy lại probe."
    }
    $payloadJson = (($payloadParts | Sort-Object Index | ForEach-Object Text) -join '')
    $result = $payloadJson | ConvertFrom-Json
    if ($result.error) { throw "Probe thất bại: $($result.error)" }
    if (-not $result.dailyAvailable -or [int]$result.selectedIndex -ne 1) {
        throw "TaskView chưa xác nhận tab ngày (available=$($result.dailyAvailable), selectedIndex=$($result.selectedIndex))."
    }

    Write-Host "Task 1002: row=$($result.rowFound), model=$($result.modelFound), progress=$($result.progress)/$($result.targetProgress), stateIndex=$($result.stateIndex), rewardClaimed=$($result.rewardClaimed), needsRecruitment=$($result.needsRecruitment), reusedTaskView=$($result.reusedOpenTaskView)."
    if ($result.navigatedToRecruitView) {
        Write-Host 'Đã điều hướng tới màn Chiêu Mộ qua state-0 task row; không bấm nút quay.'
        $heroWindow = $result.activeRecruitWindows | Where-Object { $_.windowId -eq 141 } | Select-Object -First 1
        if ($heroWindow) {
            $ticketBalance = $heroWindow.resourceBalances | Where-Object { $_.id -eq '抽卡券' } | Select-Object -First 1
            $freeReady = $heroWindow.heroState.freeControlIndex -eq 1
            Write-Host "Chiêu Mộ: freeReady=$freeReady, freeTimer='$($heroWindow.heroState.freeTimerText)', timesLabel='$($heroWindow.timesLabelValues.text)', ticketCount=$($ticketBalance.countText)."
            Write-Host "Mode handler: $($heroWindow.heroMethodSource._onBtnSingleRecruit)"
            Write-Host "Ticket check: $($heroWindow.heroMethodSource._refreshRecruitCost)"
            if ($result.drawInvoked) {
                Write-Host "Đã gọi một lượt theo mode $($result.drawMode): $($result.drawMethod). Chờ game cập nhật tiến độ; progress đọc lại=$($result.readbackProgress), confirmed=$($result.progressConfirmed)."
            }
            elseif ($result.drawMode -ge 0) {
                Write-Host "Không quay: mode $($result.drawMode), lý do=$($result.skipReason)."
            }
        }
        if ($VerboseInspect) {
            Write-Host 'Chi tiết runtime controls/models:'
            $result.activeRecruitWindows | ConvertTo-Json -Depth 8
        }
    }

    $pidAfter = & $adb -s $Serial shell pidof $package
    if ($LASTEXITCODE -ne 0 -or -not $pidAfter -or ([string]$pidAfter).Trim().Split(' ')[0] -ne $gamePid) {
        throw 'Game process đã đổi PID trong lúc probe.'
    }
    Write-Host 'Probe xong; không tự nhận thưởng.'
}
finally {
    if ($javaProcess) { $javaProcess.Dispose() }
    if ($forwardPort) { $null = & $adb -s $Serial forward --remove "tcp:$forwardPort" 2>$null }
    if (Test-Path -LiteralPath $temporaryBuild) {
        $tempRootFull = [IO.Path]::GetFullPath($env:TEMP).TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
        $temporaryBuildFull = [IO.Path]::GetFullPath($temporaryBuild)
        if (-not $temporaryBuildFull.StartsWith($tempRootFull, [StringComparison]::OrdinalIgnoreCase)) {
            throw 'Thư mục tạm JDI không nằm dưới TEMP; từ chối dọn đệ quy.'
        }
        Remove-Item -LiteralPath $temporaryBuildFull -Recurse -Force
    }
}
