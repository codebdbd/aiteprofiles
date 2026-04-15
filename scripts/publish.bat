@echo off
setlocal

set RID=%~1
if "%RID%"=="" set RID=win-x64
set PLATFORM=

if /I not "%RID%"=="win-x64" if /I not "%RID%"=="win-x86" if /I not "%RID%"=="win-arm64" (
  echo Unsupported runtime identifier: %RID%
  echo Expected one of: win-x64, win-x86, win-arm64
  exit /b 1
)

if /I "%RID%"=="win-x64" set PLATFORM=x64
if /I "%RID%"=="win-x86" set PLATFORM=x86
if /I "%RID%"=="win-arm64" set PLATFORM=ARM64

echo Stopping running AiteProfiles.exe if present...
taskkill /IM AiteProfiles.exe /F >nul 2>&1

cd /d "%~dp0.."
set VERIFY_ROOT=%TEMP%\aiteprofiles_publish_%RID%
if exist "%VERIFY_ROOT%" rmdir /s /q "%VERIFY_ROOT%"
mkdir "%VERIFY_ROOT%" >nul 2>&1
set OBJ_DIR=%VERIFY_ROOT%\obj\
set BIN_DIR=%VERIFY_ROOT%\bin\
set PUBLISH_DIR=%CD%\artifacts\publish\%RID%

dotnet publish ".\src\AiteProfiles.csproj" -c Release -r %RID% -p:PublishProfile=%RID% -p:Platform=%PLATFORM% -p:MSBuildProjectExtensionsPath=%OBJ_DIR% -p:IntermediateOutputPath=%OBJ_DIR% -p:OutputPath=%BIN_DIR% -p:PublishDir=%PUBLISH_DIR%\

endlocal
