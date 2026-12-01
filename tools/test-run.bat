@echo off
rem Sergeant Startup test run (no admin, no UAC prompt, no changes to the PC).
rem Put this file next to SergeantStartup.exe and start it. It opens the program with example apps, saves
rem layout screenshots (window, full screen wide, full screen tall; dark and light) into the "test-shots" folder
rem next to this file, copies today's log there, and closes the program again.
setlocal
set "HERE=%~dp0"
set "OUT=%HERE%test-shots"
if not exist "%HERE%SergeantStartup.exe" (
  echo SergeantStartup.exe is not next to this file.
  exit /b 1
)
if not exist "%OUT%" mkdir "%OUT%"
echo Taking screenshots. This takes about one minute...
start "" /wait "%HERE%SergeantStartup.exe" --screenshots "%OUT%"
for /f "delims=" %%F in ('dir /b /o-d "%LOCALAPPDATA%\SergeantStartup\logs\sergeant-*.log" 2^>nul') do (
  copy /y "%LOCALAPPDATA%\SergeantStartup\logs\%%F" "%OUT%\" >nul
  goto :copied
)
:copied
echo Done. Files are in: %OUT%
endlocal
