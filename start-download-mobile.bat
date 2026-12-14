@echo off
setlocal
cd /d "%~dp0"

set "PYEXE="
where py >nul 2>nul && set "PYEXE=py -3"
if not defined PYEXE if exist "%LOCALAPPDATA%\Programs\Python\Python312\python.exe" set "PYEXE=%LOCALAPPDATA%\Programs\Python\Python312\python.exe"
if not defined PYEXE where python >nul 2>nul && set "PYEXE=python"
if not defined PYEXE (
  echo Python 3 was not found.
  echo Install it from https://www.python.org/downloads/
  echo and enable "Add python.exe to PATH" during setup.
  pause
  exit /b 1
)

echo Starting Yomio Web UI for phone / PWA (DIRECT mode, no proxy)...
echo Make sure the phone and this PC are on the same Wi-Fi.
echo Allow Python through Windows Firewall on private networks if prompted.
echo.
%PYEXE% "%~dp0wnacg_web.py" --direct --host 0.0.0.0
echo.
echo Web UI stopped.
pause
