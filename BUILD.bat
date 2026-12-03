@echo off
chcp 65001 >nul
set "DOTNET_CLI_UI_LANGUAGE=en-US"
setlocal EnableExtensions DisableDelayedExpansion
pushd "%~dp0" || exit /b 1
set "RC=1"
set "RV=%~1"
if not defined RV set /p "RV=Revit year [2024/2025/2026/2027]: "
if "%RV%"=="2024" goto valid
if "%RV%"=="2025" goto valid
if "%RV%"=="2026" goto valid
if "%RV%"=="2027" goto valid
echo ERROR: Invalid Revit year.
goto finish
:valid
set /p PLUGVER=<VERSION.txt
set "SDKMAJOR=8"
set "SDKDIR=%LOCALAPPDATA%\ClearHeightChecker\dotnet"
if "%RV%"=="2027" set "SDKMAJOR=10"
if "%RV%"=="2027" set "SDKDIR=%LOCALAPPDATA%\ClearHeightChecker\dotnet10"
set "DOTNET=%SDKDIR%\dotnet.exe"
if exist "%DOTNET%" (
 "%DOTNET%" --list-sdks 2>nul | findstr /b /l /c:"%SDKMAJOR%." >nul
 if not errorlevel 1 goto local_sdk
)
set "DOTNET=dotnet"
dotnet --list-sdks 2>nul | findstr /b /l /c:"%SDKMAJOR%." >nul
if not errorlevel 1 goto have_sdk
echo Downloading .NET SDK %SDKMAJOR% to %SDKDIR%
where curl.exe >nul 2>&1 || goto sdk_fail
where tar.exe >nul 2>&1 || goto sdk_fail
if not exist "%SDKDIR%\" mkdir "%SDKDIR%"
set "SDKZIP=%TEMP%\pbcord-sdk-%RANDOM%-%RANDOM%.zip"
curl.exe -L --fail --retry 2 -o "%SDKZIP%" "https://aka.ms/dotnet/%SDKMAJOR%.0/dotnet-sdk-win-x64.zip"
if errorlevel 1 goto sdk_fail
tar.exe -xf "%SDKZIP%" -C "%SDKDIR%"
if errorlevel 1 goto sdk_fail
del /q "%SDKZIP%"
set "DOTNET=%SDKDIR%\dotnet.exe"
"%DOTNET%" --list-sdks 2>nul | findstr /b /l /c:"%SDKMAJOR%." >nul
if errorlevel 1 goto sdk_fail
:local_sdk
set "DOTNET_ROOT=%SDKDIR%"
:have_sdk
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "DOTNET_NOLOGO=1"
set "DOTNET_MULTILEVEL_LOOKUP=0"
if not exist logs\ mkdir logs
set "LOG=logs\build_%RV%.log"
"%DOTNET%" --list-sdks > "%LOG%" 2>&1
set "APIARG="
if not "%~2"=="" if /i not "%~2"=="package" goto custom
 goto compile
:custom
if not exist "%~2\RevitAPI.dll" goto fail
if not exist "%~2\RevitAPIUI.dll" goto fail
set "APIARG=-p:RevitDir=%~2"
:compile
echo Building PBCord %PLUGVER% for Revit %RV% ...
if defined APIARG goto compile_custom
"%DOTNET%" build PBCord.csproj -c Release -p:RevitVersion=%RV% -p:PluginVersion=%PLUGVER% -v:minimal >> "%LOG%" 2>&1
goto check
:compile_custom
"%DOTNET%" build PBCord.csproj -c Release -p:RevitVersion=%RV% -p:PluginVersion=%PLUGVER% "%APIARG%" -v:minimal >> "%LOG%" 2>&1
:check
if errorlevel 1 goto fail
if defined APIARG (
 "%DOTNET%" build src\Loader\PBCord.Loader.csproj -c Release -p:RevitVersion=%RV% -p:PluginVersion=%PLUGVER% "%APIARG%" -v:minimal >> "%LOG%" 2>&1
) else (
 "%DOTNET%" build src\Loader\PBCord.Loader.csproj -c Release -p:RevitVersion=%RV% -p:PluginVersion=%PLUGVER% -v:minimal >> "%LOG%" 2>&1
)
if errorlevel 1 goto fail
type "%LOG%"
if not exist "bin\Release\%RV%\PBCord.dll" goto fail
set "OUT=dist\Revit%RV%_v%PLUGVER%"
if not exist "%OUT%\PBCord\" mkdir "%OUT%\PBCord"
copy /y "bin\Release\%RV%\PBCord.dll" "%OUT%\PBCord\" >nul || goto fail
copy /y "src\Loader\bin\Release\%RV%\PBCord.Loader.dll" "%OUT%\PBCord\" >nul || goto fail
copy /y "PBCord.addin" "%OUT%\" >nul || goto fail
set "ZIP=dist\PBCord_v%PLUGVER%_Revit%RV%.zip"
tar.exe -a -c -f "%ZIP%" -C "%OUT%" PBCord PBCord.addin
if errorlevel 1 goto fail
echo SUCCESS: %ZIP%
set "RC=0"
goto finish
:sdk_fail
if defined SDKZIP if exist "%SDKZIP%" del /q "%SDKZIP%"
echo ERROR: SDK download or validation failed.
goto finish
:fail
if defined LOG if exist "%LOG%" type "%LOG%"
echo ERROR: Build or packaging failed. Do not use old packages.
:finish
popd
if "%~1"=="" pause
exit /b %RC%
