@echo off
rem Double-click to build, test and package ZIPMASTER. Output goes to the "artifacts" folder.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build\build.ps1" %*
echo.
pause
