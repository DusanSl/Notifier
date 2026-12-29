@echo off
setlocal
title Notifier Demo - Start
cd /d "%~dp0"

set "TFM=net10.0-windows10.0.19041.0"
set "BASE=http://localhost:5170"

echo [1/4] Building solution...
dotnet build Notifier.sln --nologo >nul
if errorlevel 1 (
    echo.
    echo Build failed. Run "dotnet build Notifier.sln" to see the errors.
    pause
    exit /b 1
)

netstat -ano | findstr /R /C:":5170 .*LISTENING" >nul
if not errorlevel 1 (
    echo.
    echo Port 5170 is already in use. Close the running Mock API or run stop-demo.bat first.
    pause
    exit /b 1
)

echo [2/4] Starting Mock API on %BASE% ...
start "Notifier MockApi" cmd /k dotnet run --project src\Notifier.MockApi --no-build --no-launch-profile --urls %BASE%

echo [3/4] Waiting for Mock API to respond...
set "READY="
for /L %%i in (1,1,30) do (
    if not defined READY (
        curl.exe -s -o nul --max-time 2 %BASE%/ >nul 2>&1
        if not errorlevel 1 (
            set "READY=1"
        ) else (
            ping -n 2 127.0.0.1 >nul
        )
    )
)

if not defined READY (
    echo.
    echo Mock API did not respond at %BASE% within 30 seconds.
    echo Check the "Notifier MockApi" window for errors.
    pause
    exit /b 1
)

echo [4/4] Starting tray applications...
start "" "src\Notifier.Licence\bin\Debug\%TFM%\LicenceNotifier.exe"
start "" "src\Notifier.Zk\bin\Debug\%TFM%\ZkNotifier.exe"
start "" "src\Notifier.MiniBiz\bin\Debug\%TFM%\MiniBizNotifier.exe"

echo.
echo All started. Tray icons are near the clock (click the arrow to see hidden icons).
echo Demo pages:
echo   %BASE%/licence
echo   %BASE%/zk
echo   %BASE%/minibiz
echo.
echo Run stop-demo.bat to stop everything.
echo.
pause
endlocal
