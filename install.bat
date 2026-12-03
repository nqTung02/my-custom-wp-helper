@echo off
setlocal
title WPHelper - Installer

echo ==================================================
echo   WPHelper - Local Build ^& Setup
echo ==================================================
echo.

set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo [ERROR] Built-in Windows C# compiler csc.exe was not found.
    pause
    exit /b 1
)

set "INSTALL_DIR=%LOCALAPPDATA%\WPHelper"
set "EXE_PATH=%INSTALL_DIR%\WPHelper.exe"

echo Stopping any existing WPHelper instance...
powershell -NoProfile -Command "try { Invoke-RestMethod -Method Post -Uri 'http://127.0.0.1:47821/cursor/restore' -TimeoutSec 1 | Out-Null } catch {}" >nul 2>&1
taskkill /F /IM WPHelper.exe >nul 2>&1
taskkill /F /IM RezeIconBridge.exe >nul 2>&1

if not exist "%INSTALL_DIR%" mkdir "%INSTALL_DIR%"

echo Compiling WPHelper.cs locally using Windows csc.exe...
"%CSC%" /nologo /target:winexe /optimize+ /out:"%EXE_PATH%" "%~dp0WPHelper.cs"
if errorlevel 1 (
    echo [ERROR] Compilation failed.
    pause
    exit /b 1
)

echo.
choice /C YN /M "Start WPHelper automatically when Windows boots"
if errorlevel 2 goto :launch

set "OLD_LNK=%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\Reze Icon Bridge.lnk"
if exist "%OLD_LNK%" del /F /Q "%OLD_LNK%" >nul 2>&1

set "STARTUP_LNK=%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\WPHelper.lnk"
powershell -NoProfile -Command "$ws = New-Object -ComObject WScript.Shell; $sc = $ws.CreateShortcut('%STARTUP_LNK%'); $sc.TargetPath = '%EXE_PATH%'; $sc.WorkingDirectory = '%INSTALL_DIR%'; $sc.Description = 'Local Windows companion helper for Wallpaper Engine Web wallpapers'; $sc.Save()"
echo Added WPHelper to Windows Startup.

:launch
echo Starting WPHelper.exe in the background...
start "" "%EXE_PATH%"

echo.
echo Done! Reload your wallpaper in Wallpaper Engine and the desktop controls will appear automatically.
echo Run uninstall.bat anytime to stop and remove WPHelper completely.
echo.
pause
