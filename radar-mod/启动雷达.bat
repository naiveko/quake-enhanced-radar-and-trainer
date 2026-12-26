@echo off
setlocal
set "QUAKE_RADAR_EXE=%~dp0QuakeRadar.exe"
if not exist "%QUAKE_RADAR_EXE%" set "QUAKE_RADAR_EXE=%~dp0bin\QuakeRadar.exe"
if not exist "%QUAKE_RADAR_EXE%" (
  echo QuakeRadar.exe not found.
  pause
  exit /b 1
)
start "" "%QUAKE_RADAR_EXE%"