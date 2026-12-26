@echo off
setlocal
set "QUAKE_RADAR_EXE=%~dp0QuakeRadar.exe"
if not exist "%QUAKE_RADAR_EXE%" set "QUAKE_RADAR_EXE=%~dp0bin\QuakeRadar.exe"
if not exist "%QUAKE_RADAR_EXE%" (
  echo QuakeRadar.exe not found.
  pause
  exit /b 1
)
powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath $env:QUAKE_RADAR_EXE -WorkingDirectory (Split-Path -Parent $env:QUAKE_RADAR_EXE) -Verb RunAs"