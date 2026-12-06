@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0CheckLog.ps1" -NoPause
pause
