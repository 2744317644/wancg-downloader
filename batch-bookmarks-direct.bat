@echo off
setlocal
cd /d "%~dp0"

set "BOOKMARK=%~1"
if not defined BOOKMARK set /p "BOOKMARK=Drag the bookmarks HTML file here, or enter its full path: "
if not defined BOOKMARK goto nofile

set "PY=%LOCALAPPDATA%\Programs\Python\Python312\python.exe"
if exist "%PY%" goto run_path

where py >nul 2>nul
if not errorlevel 1 goto run_py

where python >nul 2>nul
if not errorlevel 1 goto run_python

goto nopython

:run_path
"%PY%" "%~dp0batch_bookmarks.py" "%BOOKMARK%" -o "%~dp0downloads" --direct
goto done

:run_py
py -3 "%~dp0batch_bookmarks.py" "%BOOKMARK%" -o "%~dp0downloads" --direct
goto done

:run_python
python "%~dp0batch_bookmarks.py" "%BOOKMARK%" -o "%~dp0downloads" --direct
goto done

:nopython
echo.
echo Python 3 was not found.
echo Install Python 3 and enable "Add python.exe to PATH" during setup.
echo.
pause
exit /b 1

:nofile
echo.
echo No bookmarks HTML file was provided.
echo.
pause
exit /b 1

:done
echo.
echo Finished. Report: downloads\batch_report.txt
pause
