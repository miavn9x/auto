# // không sửa code

param(
    [string]$Serial = '',
    [string]$Package = 'com.thegioinuoc.vn',
    [switch]$OpenOnly,
    [switch]$ClaimLoginTask1001
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$OutputEncoding = [System.Text.UTF8Encoding]::new($false)
if ($OpenOnly -and $ClaimLoginTask1001) {
    throw 'OpenOnly and ClaimLoginTask1001 khong the dung cung luc.'
}
if (-not $OpenOnly) {
    $ClaimLoginTask1001 = $true
}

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
if ($LASTEXITCODE -ne 0) { throw 'ADB khong liet ke duoc thiet bi.' }
$onlineSerials = @(
    foreach ($line in $devices) {
        if ($line -match '^\s*([^\s]+)\s+device(?:\s|$)') { $Matches[1] }
    }
)
if ([string]::IsNullOrWhiteSpace($Serial)) {
    if ($onlineSerials.Count -ne 1) {
        throw "Can chi ro -Serial khi so thiet bi ADB online khac 1. Hien co: $($onlineSerials -join ', ')"
    }
    $Serial = $onlineSerials[0]
    Write-Host "Tu chon serial ADB duy nhat: $Serial"
}
if ($onlineSerials -notcontains $Serial) { throw "Thiet bi $Serial chua online qua ADB." }
if ($ClaimLoginTask1001) {
    if ($Package -ne 'com.thegioinuoc.vn') { throw 'Chi cho phep task 1001 cua com.thegioinuoc.vn.' }
}

$pidOutput = & $adb -s $Serial shell pidof $Package
if ($LASTEXITCODE -ne 0 -or -not $pidOutput) {
    throw "Không tìm thấy process đang chạy của $Package. Hãy mở game trước."
}
$gamePid = ([string]$pidOutput).Trim().Split(' ')[0]
if ($gamePid -notmatch '^\d+$') {
    throw "PID game không hợp lệ: $pidOutput"
}

$temporaryBuild = Join-Path $env:TEMP ("autodock-cocos-js-v3-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temporaryBuild | Out-Null
Write-Host 'Biên dịch JDI helper...'
& $javacCommand.Source --add-modules jdk.jdi -d $temporaryBuild $helperSource
if ($LASTEXITCODE -ne 0) {
    throw 'Không biên dịch được JDI helper.'
}

$forwardOutput = & $adb -s $Serial forward 'tcp:0' "jdwp:$gamePid"
if ($LASTEXITCODE -ne 0 -or ([string]$forwardOutput).Trim() -notmatch '^\d+$') {
    throw 'Không tạo được ADB JDWP forward tới game process.'
}
$forwardPort = ([string]$forwardOutput).Trim()
$requestId = [guid]::NewGuid().ToString('N')
$resultMarker = "AUTODOCK_DAILY_RESULT:${requestId}:"
$claimTaskExpression = if ($ClaimLoginTask1001) {
@'
const list = view._mc_daily_task && view._mc_daily_task._lst_daily_task; const rows = list && list._children ? list._children : []; const row = rows.find(candidate => candidate && candidate.name === "1001" && candidate.itemData && Number(candidate.itemData.id) === 1001); if (!row) { console.log("__MARKER__" + JSON.stringify({ dailyAvailable, selectedIndex, taskId: 1001, taskRowFound: false, error: "Task 1001 rendered row was not found by ID" })); return; } const stateIndex = row._ctl_state ? row._ctl_state.selectedIndex : -1; if (stateIndex !== 1) { console.log("__MARKER__" + JSON.stringify({ dailyAvailable, selectedIndex, taskId: 1001, taskRowFound: true, stateIndex, claimInvoked: false, error: "Task 1001 is not in claim-ready state" })); return; } if (typeof row._onBtnOperate !== "function") { console.log("__MARKER__" + JSON.stringify({ dailyAvailable, selectedIndex, taskId: 1001, taskRowFound: true, stateIndex, claimInvoked: false, error: "Task 1001 operate handler is unavailable" })); return; } row._onBtnOperate(); const responseDeadline = Date.now() + 8000; const waitForResponse = () => { const responseCallbackObserved = !!(row._task && row._task.rewardClaimed); if (responseCallbackObserved || Date.now() >= responseDeadline) { console.log("__MARKER__" + JSON.stringify({ dailyAvailable, selectedIndex, taskId: 1001, taskRowFound: true, stateIndex, claimInvoked: true, responseCallbackObserved, serverReadback: "not independently verified" })); return; } setTimeout(waitForResponse, 150); }; setTimeout(waitForResponse, 100);
'@
} else {
    "console.log('__MARKER__' + JSON.stringify({ dailyAvailable, selectedIndex }));"
}
$claimTaskExpression = $claimTaskExpression.Replace('__MARKER__', $resultMarker)
$javascript = @"
(() => {
    if (typeof System === 'undefined' || typeof System.get !== 'function') throw new Error('Cocos module registry unavailable');
    const ui = System.get('chunks:///_virtual/UIManager.ts').UIManager;
    const win = System.get('chunks:///_virtual/UIWindowType.ts').UIWindowType;
    if (!ui || !win || !ui.instance || typeof ui.instance.show !== 'function') throw new Error('UIManager.show unavailable');
    const manager = ui.instance;
    const taskViewType = win.TASK_VIEW;
    manager.show(taskViewType, 1);
    const deadline = Date.now() + 10000;
    const selectDailyTab = () => {
        const entry = manager._windows.find(candidate => candidate && candidate.cfg && candidate.cfg.id === taskViewType);
        const view = entry && entry.view;
        if (view && typeof view._onBtnDailyTask === 'function') {
            const dailyAvailable = !!view._isDailyOpen;
            view._onBtnDailyTask();
            const selectedIndex = view._ctl_panel ? view._ctl_panel.selectedIndex : -1;
            __CLAIM_TASK_EXPRESSION__
            return;
        }
        if (Date.now() >= deadline) {
            console.log('$resultMarker' + JSON.stringify({ dailyAvailable: false, selectedIndex: -1, error: 'TaskView did not load' }));
            return;
        }
        setTimeout(selectDailyTab, 100);
    };
    setTimeout(selectDailyTab, 100);
})();
"@
$javascript = $javascript.Replace('__CLAIM_TASK_EXPRESSION__', $claimTaskExpression)

try {
    Write-Host "Game PID: $gamePid"
    Write-Host "ADB JDWP forward: tcp:$forwardPort"
    if ($ClaimLoginTask1001) {
        Write-Host 'Tìm row itemData.id=1001; chỉ gọi handler khi state index=1.'
    } else {
        Write-Host 'Đợi TaskView nạp, sau đó gọi handler Cocos btn_daily để chọn tab ngày; không gửi tap/tọa độ.'
    }
    $startInfo = [Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = $javaCommand.Source
    $quotedBuild = '"' + $temporaryBuild + '"'
    $quotedJavascript = '"' + $javascript.Replace('"', '\"') + '"'
    $startInfo.Arguments = "--add-modules jdk.jdi -cp $quotedBuild CocosGameThreadInvoke $forwardPort $quotedJavascript"
    $startInfo.UseShellExecute = $false
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true

    $javaProcess = [Diagnostics.Process]::new()
    $javaProcess.StartInfo = $startInfo
    if (-not $javaProcess.Start()) {
        throw 'Không khởi chạy được JDI helper.'
    }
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
        throw 'Gọi JavaScript qua Cocos game thread thất bại; xem lỗi JDI phía trên.'
    }

    $waitDeadline = [DateTime]::UtcNow.AddSeconds(12)
    $selectionOutput = $null
    do {
        $logLines = & $adb -s $Serial logcat -d -t 1200 -s 'Cocos:D' '*:S'
        $selectionOutput = $logLines | Select-String -SimpleMatch $resultMarker | Select-Object -Last 1
        if ($selectionOutput) { break }
        Start-Sleep -Milliseconds 250
    } while ([DateTime]::UtcNow -lt $waitDeadline)

    if (-not $selectionOutput) {
        throw 'TaskView chưa xác nhận được handler btn_daily trong 12 giây.'
    }
    $markerIndex = $selectionOutput.Line.IndexOf($resultMarker, [StringComparison]::Ordinal)
    $selection = $selectionOutput.Line.Substring($markerIndex + $resultMarker.Length) | ConvertFrom-Json
    if (-not $selection.dailyAvailable) {
        throw 'TaskView từ chối tab ngày hoặc chưa nạp được; xem log Cocos để biết trạng thái.'
    }
    if ([int]$selection.selectedIndex -ne 1) {
        throw "Handler btn_daily không chọn đúng tab ngày (selectedIndex=$($selection.selectedIndex))."
    }
    if ($ClaimLoginTask1001) {
        if (-not $selection.taskRowFound) { throw "Không tìm được row task 1001 theo ID: $($selection.error)" }
        if (-not $selection.claimInvoked) {
            throw "Task 1001 chưa ở trạng thái nhận thưởng (stateIndex=$($selection.stateIndex)); không gọi nút dùng chung."
        }
        if (-not $selection.responseCallbackObserved) { throw "Da goi handler task 1001 nhung chua thay response callback; trang thai nhan Unknown." }; Write-Host "Response callback task 1001 da chay; server readback doc lap chua xac minh."
    }
    Write-Host "TaskView đã nạp; handler btn_daily xác nhận selectedIndex=$($selection.selectedIndex)."

    $pidAfter = & $adb -s $Serial shell pidof $Package
    if ($LASTEXITCODE -ne 0 -or -not $pidAfter -or ([string]$pidAfter).Trim().Split(' ')[0] -ne $gamePid) {
        throw 'Game process đã đổi PID sau lần gọi; không xác nhận TaskView được mở.'
    }
    Write-Host 'Game process còn giữ nguyên PID. TaskView đã chọn tab Nhiệm Vụ Hàng Ngày qua handler btn_daily.'
}
finally {
    if ($javaProcess) { $javaProcess.Dispose() }
    $null = & $adb -s $Serial forward --remove "tcp:$forwardPort" 2>$null
}
