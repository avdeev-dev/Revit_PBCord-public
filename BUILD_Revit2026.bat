@echo off
call "%~dp0BUILD.bat" 2026 %*
set "RC=%ERRORLEVEL%"
if /i not "%~1"=="package" pause
exit /b %RC%
