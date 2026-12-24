@echo off
setlocal
pushd "%~dp0"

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
