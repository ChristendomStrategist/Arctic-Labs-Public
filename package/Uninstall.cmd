@echo off
rem Removes FtlAccess Plus from the FTL folder. See "Read me.txt".
if not exist "%~dp0files\setup.ps1" (
  echo The "files" folder is missing. Extract the whole zip first, then run Uninstall.cmd from the extracted folder.
  echo.
  pause
  exit /b 1
)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0files\setup.ps1" -Remove
echo.
pause
