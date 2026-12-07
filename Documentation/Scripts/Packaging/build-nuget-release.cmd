@echo off
setlocal
where pwsh >nul 2>nul
if errorlevel 1 (
  echo ERROR: PowerShell 7 (pwsh) is required. Install it from https://learn.microsoft.com/powershell/.
  exit /b 1
)
pwsh -NoLogo -NoProfile -File "%~dp0Build-NuGet-Release.ps1"
exit /b %ERRORLEVEL%
