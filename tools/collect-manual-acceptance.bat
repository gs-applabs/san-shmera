@echo off
setlocal
if "%~1"=="" (
  echo Usage: collect-manual-acceptance.bat "path-to-preview-exe" "certified-runtime-identity.json"
  exit /b 2
)
if "%~2"=="" (
  echo Certified runtime identity manifest is required.
  exit /b 2
)
powershell.exe -NoProfile -File "%~dp0collect-manual-acceptance.ps1" -PreviewExe "%~1" -IdentityManifest "%~2"
exit /b %ERRORLEVEL%
