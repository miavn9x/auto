@echo off
setlocal
pushd "%~dp0"

powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "$target = [System.IO.Path]::GetFullPath((Join-Path (Get-Location).Path 'bin\AutoDock.exe')); $apps = @(Get-Process -Name AutoDock -ErrorAction SilentlyContinue | Where-Object { try { $_.Path -and [System.IO.Path]::GetFullPath($_.Path).Equals($target, [System.StringComparison]::OrdinalIgnoreCase) } catch { $false } }); foreach ($app in $apps) { if ($app.MainWindowHandle -ne 0) { [void]$app.CloseMainWindow() } }; if ($apps.Count -gt 0) { Start-Sleep -Seconds 3; $remaining = @(Get-Process -Name AutoDock -ErrorAction SilentlyContinue | Where-Object { try { $_.Path -and [System.IO.Path]::GetFullPath($_.Path).Equals($target, [System.StringComparison]::OrdinalIgnoreCase) } catch { $false } }); if ($remaining.Count -gt 0) { $remaining | Stop-Process -Force } }"
if errorlevel 1 goto failed

dotnet build AutoDock.sln -c Release --nologo
if errorlevel 1 goto failed

if /i "%~1"=="test" (
    dotnet run --project tests\AutoDock.Tests\AutoDock.V2.Tests.csproj -c Release --no-build
    if errorlevel 1 goto failed
)

popd
exit /b 0

:failed
popd
exit /b 1
