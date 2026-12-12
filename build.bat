@echo off
cd /d "%~dp0"
if exist "%~dp0installer.ps1" goto run
echo.
echo  =====================================================================
echo   Please EXTRACT the archive first: right-click the zip - "Extract All..."
echo   then open the extracted folder and double-click build.bat there.
echo  =====================================================================
echo.
pause
exit /b 1
:run
start "" powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "%~dp0installer.ps1"
exit /b 0
