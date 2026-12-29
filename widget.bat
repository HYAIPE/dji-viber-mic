@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0src\build.ps1"
if errorlevel 1 (
  echo Could not build the widget. If it is running, close it first.
  pause
  exit /b 1
)
start "" "%~dp0DJI Vibe Mic.exe"
