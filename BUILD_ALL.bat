@echo off
setlocal
for %%Y in (2024 2025 2026 2027) do (
 call "%~dp0BUILD_Revit%%Y.bat" package
 if errorlevel 1 goto fail
)
echo All packages built.
pause
exit /b 0
:fail
echo Build failed.
pause
exit /b 1
