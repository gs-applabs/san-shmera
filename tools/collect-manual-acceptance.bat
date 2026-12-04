@echo off
setlocal
if "%~1"=="" (
  echo Usage: collect-manual-acceptance.bat "path-to-preview-exe" SHA256
  echo Use the exact executable hash from certified CI evidence.
  exit /b 2
)
if "%~2"=="" (
  echo Expected SHA256 is required. No test is inferred or executed.
  exit /b 2
)
powershell.exe -NoProfile -File "%~dp0collect-manual-acceptance.ps1" -PreviewExe "%~1" -ExpectedSha256 "%~2"
exit /b %ERRORLEVEL%
