@echo off
setlocal
title WPHelper - Uninstaller

echo Stopping WPHelper.exe...
powershell -NoProfile -Command "try { Invoke-RestMethod -Method Post -Uri 'http://127.0.0.1:47821/cursor/restore' -TimeoutSec 1 | Out-Null } catch {}" >nul 2>&1
taskkill /F /IM WPHelper.exe >nul 2>&1

set "STARTUP_LNK=%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\WPHelper.lnk"
if exist "%STARTUP_LNK%" (
    del /F /Q "%STARTUP_LNK%"
    echo Removed Startup shortcut.
)

set "INSTALL_DIR=%LOCALAPPDATA%\WPHelper"
if exist "%INSTALL_DIR%" (
    rmdir /S /Q "%INSTALL_DIR%"
    echo Removed %INSTALL_DIR%.
)

echo.
echo WPHelper has been completely removed.
pause
