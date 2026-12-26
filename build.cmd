@echo off
setlocal
pushd "%~dp0"

set "DOTNET="
where dotnet >nul 2>nul
if not errorlevel 1 (
    for /f "delims=" %%i in ('dotnet --list-sdks 2^>nul') do set "DOTNET=dotnet"
)
if not defined DOTNET if exist "%USERPROFILE%\.dotnet\dotnet.exe" (
    for /f "delims=" %%i in ('"%USERPROFILE%\.dotnet\dotnet.exe" --list-sdks 2^>nul') do set "DOTNET=%USERPROFILE%\.dotnet\dotnet.exe"
)
if not defined DOTNET (
    echo [build] Khong tim thay .NET SDK tren may.
    echo [build] Can cai .NET 10 SDK, vi du: winget install Microsoft.DotNet.SDK.10
    goto failed
)

if /i "%~1"=="verify" (
    "%DOTNET%" build AutoDock.slnx -c Release --nologo -p:UseAppHost=false -p:OutputPath=..\..\bin\build-test\
    if errorlevel 1 goto failed
    if /i "%~2"=="test" (
        "%DOTNET%" bin\build-test\AutoDock.Tests.dll
        if errorlevel 1 goto failed
    )
    echo [build] Kiem tra AI: bin\build-test\
    popd
    exit /b 0
)

powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "$target = [System.IO.Path]::GetFullPath((Join-Path (Get-Location).Path 'bin\AutoDock.exe')); $apps = @(Get-Process -Name AutoDock -ErrorAction SilentlyContinue | Where-Object { try { $_.Path -and [System.IO.Path]::GetFullPath($_.Path).Equals($target, [System.StringComparison]::OrdinalIgnoreCase) } catch { $false } }); foreach ($app in $apps) { if ($app.MainWindowHandle -ne 0) { [void]$app.CloseMainWindow() } }; if ($apps.Count -gt 0) { Start-Sleep -Seconds 3; $remaining = @(Get-Process -Name AutoDock -ErrorAction SilentlyContinue | Where-Object { try { $_.Path -and [System.IO.Path]::GetFullPath($_.Path).Equals($target, [System.StringComparison]::OrdinalIgnoreCase) } catch { $false } }); if ($remaining.Count -gt 0) { $remaining | Stop-Process -Force } }"
if errorlevel 1 goto failed

"%DOTNET%" build AutoDock.slnx -c Release --nologo
if errorlevel 1 goto failed

if /i "%~1"=="test" (
    "%DOTNET%" bin\tests\AutoDock.Tests.dll
    if errorlevel 1 goto failed
)

if /i "%~1"=="portable" (
    if exist "bin\.publish-stage" rmdir /s /q "bin\.publish-stage"
    if exist "bin\portable" rmdir /s /q "bin\portable"
    "%DOTNET%" publish src\AutoDock\AutoDock.csproj -c Release -r win-x64 --self-contained true --nologo -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:SatelliteResourceLanguages=en -p:DebugType=None -p:DebugSymbols=false -p:OutputPath=..\..\bin\.publish-stage -o bin\portable
    if errorlevel 1 goto failed
    if exist "bin\.publish-stage" rmdir /s /q "bin\.publish-stage"
    echo [build] Ban portable: bin\portable\AutoDock.exe
)

popd
exit /b 0

:failed
popd
exit /b 1
