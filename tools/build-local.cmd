@echo off
setlocal
where pwsh.exe >nul 2>nul
if errorlevel 1 (
  echo PowerShell 7 ^(pwsh.exe^) is required.
  exit /b 1
)
if "%~1"=="" (
  pwsh.exe -NoLogo -NoProfile -File "%~dp0build-local.ps1"
) else (
  pwsh.exe -NoLogo -NoProfile -File "%~dp0build-local.ps1" -RevitVersion "%~1"
)
exit /b %errorlevel%
