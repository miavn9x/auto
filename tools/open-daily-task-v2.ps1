param(
    [string]$Serial = '127.0.0.1:5565',
    [string]$Package = 'com.thegioinuoc.vn'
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
    throw "Thiết bị $Serial chưa online qua ADB."
}

$packagePaths = & $adb -s $Serial shell pm path $Package
if ($LASTEXITCODE -ne 0 -or -not $packagePaths) {
    throw "Không tìm thấy package $Package trên thiết bị $Serial."
}

$packageDump = & $adb -s $Serial shell dumpsys package $Package
if ($LASTEXITCODE -ne 0) {
    throw "Không đọc được metadata package $Package."
}

$projectRoot = Split-Path $PSScriptRoot -Parent
$xapkDirectory = Join-Path $projectRoot 'bin/tools'
$xapk = Get-ChildItem -LiteralPath $xapkDirectory -Filter '*.xapk' -File -ErrorAction SilentlyContinue |
    Select-Object -First 1
if (-not $xapk) {
    throw "Không tìm thấy XAPK local trong $xapkDirectory để rà static."
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$xapkArchive = [IO.Compression.ZipFile]::OpenRead($xapk.FullName)
try {
    $itApkEntry = $xapkArchive.GetEntry('IT.apk')
    if (-not $itApkEntry) {
        throw 'XAPK không có IT.apk để rà tài nguyên game.'
    }

    $staticApkPath = Join-Path $env:TEMP 'autodock-daily-task-v2-IT.apk'
    [IO.Compression.ZipFileExtensions]::ExtractToFile($itApkEntry, $staticApkPath, $true)
}
finally {
    $xapkArchive.Dispose()
}

$staticApk = [IO.Compression.ZipFile]::OpenRead($staticApkPath)
try {
    $achievementXml = $null
    foreach ($entry in $staticApk.Entries | Where-Object { $_.FullName -match 'assets/assets/language_vi/import/.+\.json$' }) {
        $reader = [IO.StreamReader]::new($entry.Open())
        try { $resourceText = $reader.ReadToEnd() } finally { $reader.Dispose() }
        $resourceText = $resourceText.Replace('\r\n', "`n").Replace('\"', '"')
        $start = $resourceText.IndexOf('Achievement/Main.xml', [StringComparison]::Ordinal)
        if ($start -ge 0) {
            $next = $resourceText.IndexOf('<!-- Achievement/MoviePop.xml -->', $start, [StringComparison]::Ordinal)
            if ($next -lt 0) { $next = [Math]::Min($resourceText.Length, $start + 1800) }
            $achievementXml = $resourceText.Substring($start, $next - $start)
            break
        }
    }

    $achievementPrefab = $staticApk.Entries | Where-Object { $_.FullName -match 'assets/assets/ui_achievement/native/.+\.bin$' } | Select-Object -First 1
    $prefabText = ''
    if ($achievementPrefab) {
        $stream = $achievementPrefab.Open()
        $memory = [IO.MemoryStream]::new()
        try { $stream.CopyTo($memory); $prefabText = [Text.Encoding]::ASCII.GetString($memory.ToArray()) }
        finally { $stream.Dispose(); $memory.Dispose() }
    }
}
finally {
    $staticApk.Dispose()
}

$ErrorActionPreference = 'Continue'
$null = & $adb -s $Serial shell run-as $Package pwd *>$null
$runAsExitCode = $LASTEXITCODE
$ErrorActionPreference = 'Stop'
$isDebuggable = $runAsExitCode -eq 0

Write-Host "Package: $Package"
Write-Host "Thiết bị: $Serial"
Write-Host 'APK paths:'
$packagePaths | ForEach-Object { Write-Host "  $_" }
Write-Host "run-as/debuggable: $isDebuggable"

Write-Host 'Static Achievement/Main.xml controls:'
if ($achievementXml) {
    foreach ($id in @('btn_daily', 'btn_main', 'btn_video')) {
        $match = [regex]::Match($achievementXml, '<string[^>]*mz="' + [regex]::Escape($id) + '"[^>]*>(.*?)</string>')
        if ($match.Success) { Write-Host "  $id = $($match.Groups[1].Value)" }
    }
}
else {
    Write-Host '  Vietnamese Achievement/Main.xml labels not found.'
}

$hasCloseNode = $prefabText.Contains('btn_close')
$closeNearFunctionPreview = $false
if ($hasCloseNode) {
    $closeIndex = $prefabText.IndexOf('btn_close', [StringComparison]::Ordinal)
    $previewIndex = $prefabText.LastIndexOf('FunctionPreviewPop', $closeIndex, [StringComparison]::Ordinal)
    $closeNearFunctionPreview = $previewIndex -ge 0 -and ($closeIndex - $previewIndex) -lt 500
}
Write-Host "Static FGUI btn_close node: $hasCloseNode; near FunctionPreviewPop: $closeNearFunctionPreview"

$componentLines = $packageDump | Select-String -Pattern 'Activity Resolver Table:|Service Resolver Table:|Provider Resolver Table:|com\.thegioinuoc\.vn/|android\.intent\.action\.VIEW|BROWSABLE|exported=true|exported=false|https:|vssj:' | Select-Object -First 80
if ($componentLines) {
    Write-Host 'Component/intent metadata candidates:'
    $componentLines | ForEach-Object { Write-Host "  $($_.Line.Trim())" }
}
else {
    Write-Host 'No exported component/intent evidence found in package dump.'
}

Write-Host ''
Write-Host 'Static route fact: daily selector args[0] = 1. btn_daily/btn_main above are resource IDs, not externally callable methods.'
Write-Host 'ADB cannot call those Cocos node names. This probe sends no tap, intent, broadcast, or game action.'
Write-Host 'A semantic opener requires a verified exported endpoint or an approved in-process bridge; this script only reports whether package metadata exposes a candidate.'
