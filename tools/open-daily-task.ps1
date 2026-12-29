param(
    [string]$Serial = '127.0.0.1:5555',
    [ValidateSet('Both', 'Daily', 'Development')]
    [string]$Tab = 'Both'
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$adb = 'C:\Program Files (x86)\Android\android-sdk\platform-tools\adb.exe'

if (-not (Test-Path -LiteralPath $adb)) {
    throw "Không tìm thấy Android SDK ADB tại: $adb"
}

$devices = & $adb devices
if ($LASTEXITCODE -ne 0) {
    throw 'Không đọc được danh sách thiết bị ADB.'
}

$isOnline = $devices | Where-Object { $_ -match "^$([regex]::Escape($Serial))\s+device$" }
if (-not $isOnline) {
    throw "Thiết bị $Serial chưa online qua ADB. Không gửi thao tác chạm."
}

$sizeOutput = & $adb -s $Serial shell wm size
if ($LASTEXITCODE -ne 0 -or $sizeOutput -notmatch '(\d+)x(\d+)') {
    throw "Không đọc được kích thước màn hình từ thiết bị $Serial."
}

$width = [int]$Matches[1]
$height = [int]$Matches[2]
$x = [Math]::Round($width * (48.0 / 720.0))
$y = [Math]::Round($height * (1048.0 / 1280.0))
$dailyTabX = [Math]::Round($width * (570.0 / 720.0))
$developmentTabX = [Math]::Round($width * (672.0 / 720.0))
$tabY = [Math]::Round($height * (1190.0 / 1280.0))
$backX = [Math]::Round($width * (54.0 / 720.0))
$backY = [Math]::Round($height * (1186.0 / 1280.0))

Write-Host "Thiết bị: $Serial ($width x $height)"
Write-Host "Mở bảng từ thẻ clipboard HUD tại ($x, $y); game cần đang ở HUD."

& $adb -s $Serial shell input tap $x $y
if ($LASTEXITCODE -ne 0) {
    throw 'ADB không gửi được thao tác chạm.'
}

Start-Sleep -Milliseconds 900
$tabsToTry = if ($Tab -eq 'Both') { @('Daily', 'Development') } else { @($Tab) }
foreach ($tabToTry in $tabsToTry) {
    if ($tabToTry -eq 'Daily') {
        $tabX = $dailyTabX
        $tabLabel = 'Nhiệm Vụ Hàng Ngày'
        $fileName = 'autodock-daily-task-daily.png'
    }
    else {
        $tabX = $developmentTabX
        $tabLabel = 'Nhiệm Vụ Phát Triển'
        $fileName = 'autodock-daily-task-development.png'
    }

    Write-Host "Chạm tab $tabLabel tại ($tabX, $tabY)."
    & $adb -s $Serial shell input tap $tabX $tabY
    if ($LASTEXITCODE -ne 0) {
        throw "ADB không gửi được thao tác chọn tab $tabLabel."
    }
    Start-Sleep -Milliseconds 700

    $remoteScreenshot = "/sdcard/$fileName"
    $localScreenshot = Join-Path $env:TEMP $fileName
    & $adb -s $Serial shell screencap -p $remoteScreenshot
    if ($LASTEXITCODE -ne 0) {
        throw "Không chụp được ảnh sau khi chọn tab $tabLabel."
    }

    & $adb -s $Serial pull $remoteScreenshot $localScreenshot | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw "Không tải được ảnh sau khi chọn tab $tabLabel."
    }

    Write-Host "Ảnh $tabLabel`: $localScreenshot"
}

Write-Host "Chạm mũi tên quay lại đã thử thành công tại ($backX, $backY)."
& $adb -s $Serial shell input tap $backX $backY
if ($LASTEXITCODE -ne 0) {
    throw 'ADB không gửi được thao tác quay lại HUD.'
}
Start-Sleep -Milliseconds 700

$backScreenshot = '/sdcard/autodock-daily-task-back.png'
$backScreenshotLocal = Join-Path $env:TEMP 'autodock-daily-task-back.png'
& $adb -s $Serial shell screencap -p $backScreenshot
if ($LASTEXITCODE -ne 0) {
    throw 'Không chụp được ảnh sau thao tác quay lại.'
}
& $adb -s $Serial pull $backScreenshot $backScreenshotLocal | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw 'Không tải được ảnh sau thao tác quay lại.'
}
Write-Host "Ảnh sau khi quay lại HUD: $backScreenshotLocal"
