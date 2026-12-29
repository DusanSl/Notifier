@echo off
setlocal
title Notifier Demo - Stop

for %%P in (MiniBizNotifier.exe LicenceNotifier.exe ZkNotifier.exe) do (
    taskkill /F /IM %%P >nul 2>&1
)

taskkill /F /IM Notifier.MockApi.exe >nul 2>&1
for /f "tokens=2 delims=," %%P in ('tasklist /FI "WINDOWTITLE eq Notifier MockApi*" /FO CSV /NH 2^>nul') do (
    taskkill /F /T /PID %%~P >nul 2>&1
)

echo All Notifier demo processes stopped.
ping -n 3 127.0.0.1 >nul
endlocal
