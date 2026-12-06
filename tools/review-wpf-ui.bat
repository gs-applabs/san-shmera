@echo off
setlocal
set "EXE=%~1"
if not defined EXE set "EXE=%ProgramFiles%\Chronikologio Heritage Preview\Chronikologio.Wpf.Preview.exe"
if not exist "%EXE%" (
  echo Preview executable not found. Drag the installed preview EXE onto this BAT.
  exit /b 2
)
echo Use only the new preview version supporting --review-ui.
echo Review mode uses temporary application settings and private calendar.
echo Do not open personal GEDCOM files, export data, check updates or follow external links.
echo Test keyboard, screen reader, physical display scaling and theme switching.
echo No installation or system configuration changes are performed by this BAT.
start "" /wait "%EXE%" --review-ui
set "RC=%ERRORLEVEL%"
echo Review exited with code %RC%. Record manual results using the checklist.
exit /b %RC%
