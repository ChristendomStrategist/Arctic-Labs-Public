@echo off
setlocal
title PIE Access setup
rem Finds Plague Inc: a folder given on the command line, this folder, then every Steam library.
set "GAME="
if not "%~1"=="" if exist "%~1\PlagueIncEvolved.exe" set "GAME=%~1"
if not "%~1"=="" if not defined GAME echo There is no PlagueIncEvolved.exe in "%~1".& goto :fail
if not defined GAME if exist "%~dp0PlagueIncEvolved.exe" set "GAME=%~dp0."
if defined GAME goto :found
set "STEAM="
for /f "tokens=2,*" %%A in ('reg query "HKCU\Software\Valve\Steam" /v SteamPath 2^>nul ^| "%SystemRoot%\System32\find.exe" "SteamPath"') do set "STEAM=%%B"
if not defined STEAM for /f "tokens=2,*" %%A in ('reg query "HKLM\SOFTWARE\WOW6432Node\Valve\Steam" /v InstallPath 2^>nul ^| "%SystemRoot%\System32\find.exe" "InstallPath"') do set "STEAM=%%B"
if not defined STEAM goto :notfound
set "STEAM=%STEAM:/=\%"
if exist "%STEAM%\steamapps\common\PlagueInc\PlagueIncEvolved.exe" set "GAME=%STEAM%\steamapps\common\PlagueInc"
if defined GAME goto :found
if not exist "%STEAM%\steamapps\libraryfolders.vdf" goto :notfound
for /f usebackq^ tokens^=4^ delims^=^" %%P in (`%SystemRoot%\System32\findstr.exe /c:"\"path\"" "%STEAM%\steamapps\libraryfolders.vdf"`) do if exist "%%P\steamapps\common\PlagueInc\PlagueIncEvolved.exe" set "GAME=%%P\steamapps\common\PlagueInc"
if defined GAME goto :found
:notfound
echo Could not find Plague Inc: Evolved.
echo Drag the PlagueInc folder onto this file to say where it is.
goto :fail
:found
echo Plague Inc is in %GAME%
for %%P in (PlagueIncEvolved PlagueIncSC) do (
  "%SystemRoot%\System32\tasklist.exe" /fi "imagename eq %%P.exe" 2>nul | "%SystemRoot%\System32\find.exe" /i "%%P.exe" >nul && (
    echo %%P is still running. Close it, then run this again.
    goto :fail
  )
)
if exist "%GAME%\doorstop_config.ini" (
  "%SystemRoot%\System32\findstr.exe" /c:"PieLoader.dll" "%GAME%\doorstop_config.ini" >nul || (
    echo Another mod, probably BepInEx, already uses the loader PIE Access needs in this folder.
    echo Remove that mod first, then run this again.
    goto :fail
  )
)
call :cleanold "%GAME%\PlagueIncEvolved_Data\Managed" || goto :fail
call :cleanold "%GAME%\ScenarioCreator\PlagueIncSC_Data\Managed" || goto :fail
rem Speech libraries that earlier builds used; Prism has replaced them.
for %%F in (Tolk.dll nvdaControllerClient64.dll SAAPI64.dll) do if exist "%GAME%\PIE-Access\%%F" del "%GAME%\PIE-Access\%%F"
rem When this was unzipped straight into the game folder the files are already in place.
if exist "%~dp0PlagueIncEvolved.exe" goto :done
if not exist "%GAME%\PIE-Access" mkdir "%GAME%\PIE-Access"
copy /y "%~dp0PIE-Access\*" "%GAME%\PIE-Access" >nul || goto :copyfail
copy /y "%~dp0winhttp.dll" "%GAME%" >nul || goto :copyfail
copy /y "%~dp0doorstop_config.ini" "%GAME%" >nul || goto :copyfail
if exist "%GAME%\ScenarioCreator\PlagueIncSC.exe" (
  copy /y "%~dp0ScenarioCreator\*" "%GAME%\ScenarioCreator" >nul || goto :copyfail
  if not exist "%GAME%\ScenarioCreator\PIE-Access" mkdir "%GAME%\ScenarioCreator\PIE-Access"
  copy /y "%~dp0ScenarioCreator\PIE-Access\*" "%GAME%\ScenarioCreator\PIE-Access" >nul || goto :copyfail
)
:done
echo.
echo PIE Access is installed. Start Plague Inc from Steam as usual.
echo Game updates no longer remove it, so there is no need to run this again after one.
if defined GLACIER exit /b 0
echo.
pause
exit /b 0
:copyfail
echo Windows would not let this copy files into the game folder.
:fail
if defined GLACIER exit /b 1
echo.
echo PIE Access was not installed.
pause
exit /b 1

rem %1 is one application's Managed folder. Takes out everything PIE Access 1.14.2 and earlier put
rem there. The game's own code file is only touched when an old PIE Access is still patched into it.
:cleanold
if not exist "%~1\Assembly-CSharp.dll" exit /b 0
"%SystemRoot%\System32\findstr.exe" /m /c:"AccessibilityMgr" /c:"PIEBootstrap" /c:"SCBootstrap" "%~1\Assembly-CSharp.dll" >nul || goto :notpatched
if not exist "%~1\Assembly-CSharp.dll.pie-vanilla.bak" goto :verify
"%SystemRoot%\System32\findstr.exe" /m /c:"AccessibilityMgr" /c:"PIEBootstrap" /c:"SCBootstrap" "%~1\Assembly-CSharp.dll.pie-vanilla.bak" >nul && goto :verify
copy /y "%~1\Assembly-CSharp.dll.pie-vanilla.bak" "%~1\Assembly-CSharp.dll" >nul || goto :denied
echo Put the game's own file back in place of the one an older PIE Access changed.
:notpatched
for %%F in (Assembly-CSharp.dll.pie-vanilla.bak Accessibility.dll 0Harmony.dll Tolk.dll nvdaControllerClient64.dll SAAPI64.dll) do if exist "%~1\%%F" del "%~1\%%F"
if exist "%~1\Accessibility\" (
  for %%F in (Tolk.dll nvdaControllerClient64.dll SAAPI64.dll pie-access-version.txt) do if exist "%~1\Accessibility\%%F" del "%~1\Accessibility\%%F"
  rd "%~1\Accessibility" 2>nul
)
exit /b 0
:verify
rem Glacier shows the player only the last line, and has a Retry button.
if defined GLACIER (
  echo An older PIE Access is built into this copy of the game. In Steam, open the properties of Plague Inc: Evolved, choose Installed Files, then Verify integrity of game files. When that is done, choose Retry here. Your saves are not affected.
  exit /b 1
)
echo.
echo An older PIE Access is built into this copy of the game, with no original to go back to.
echo Let Steam restore it first:
echo   In Steam, open the properties of Plague Inc: Evolved, choose Installed Files,
echo   then Verify integrity of game files.
echo Then run this again. Your saves and settings are not affected.
exit /b 1
:denied
echo Windows would not let this change files in the game folder.
exit /b 1
