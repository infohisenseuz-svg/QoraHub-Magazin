@echo off
rem Double-click: asks for administrator rights, then runs the installer.
net session >nul 2>&1 || (powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs" & exit /b)
powershell -NoProfile -ExecutionPolicy Bypass -NoExit -File "%~dp0install-magazin.ps1"
