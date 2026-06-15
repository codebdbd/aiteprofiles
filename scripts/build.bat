@echo off
setlocal
cd /d "%~dp0.."
dotnet build "src\AiteProfiles.csproj" -c Debug -p:Platform=x64
if %ERRORLEVEL% neq 0 (
    echo Build failed.
    exit /b 1
)
dotnet test "tests\AiteProfiles.Tests\AiteProfiles.Tests.csproj" --no-build
endlocal

