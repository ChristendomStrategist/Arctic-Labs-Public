@echo off
rem Installs FtlAccess Plus into the FTL folder. See "Read me.txt".
if not exist "%~dp0files\setup.ps1" (
  echo The "files" folder is missing. Extract the whole zip first, then run Install.cmd from the extracted folder.
  echo.
  pause
  exit /b 1
)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0files\setup.ps1"
echo.
pause
