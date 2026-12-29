param(
    [string]$Serial = '127.0.0.1:5565',
    [string]$Package = 'com.thegioinuoc.vn'
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$OutputEncoding = [System.Text.UTF8Encoding]::new($false)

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
if ($LASTEXITCODE -ne 0 -or -not ($devices | Where-Object { $_ -match "^$([regex]::Escape($Serial))\s+device$" })) {
    throw "Thiết bị $Serial chưa online qua ADB."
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
$javascript = "(() => { if (typeof System === 'undefined' || typeof System.get !== 'function') { throw new Error('Cocos module registry unavailable'); } const ui = System.get('chunks:///_virtual/UIManager.ts').UIManager; const win = System.get('chunks:///_virtual/UIWindowType.ts').UIWindowType; if (!ui || !win || !ui.instance || typeof ui.instance.show !== 'function') { throw new Error('UIManager.show unavailable'); } const manager = ui.instance; const taskViewType = win.TASK_VIEW; manager.show(taskViewType, 1); const deadline = Date.now() + 10000; const selectDailyTab = () => { const entry = manager._windows.find(candidate => candidate && candidate.cfg && candidate.cfg.id === taskViewType); const view = entry && entry.view; if (view && typeof view._onBtnDailyTask === 'function') { const dailyAvailable = !!view._isDailyOpen; view._onBtnDailyTask(); const selectedIndex = view._ctl_panel ? view._ctl_panel.selectedIndex : -1; console.log('$resultMarker' + JSON.stringify({ dailyAvailable, selectedIndex })); return; } if (Date.now() >= deadline) { console.log('$resultMarker' + JSON.stringify({ dailyAvailable: false, selectedIndex: -1, error: 'TaskView did not load' })); return; } setTimeout(selectDailyTab, 100); }; setTimeout(selectDailyTab, 100); })();"

try {
    Write-Host "Game PID: $gamePid"
    Write-Host "ADB JDWP forward: tcp:$forwardPort"
    Write-Host 'Đợi TaskView nạp, sau đó gọi handler Cocos btn_daily để chọn tab ngày; không gửi tap/tọa độ.'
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
