@echo off
setlocal
cd /d "%~dp0.."
dotnet build "src\AiteProfiles.csproj" -c Debug -p:Platform=x64
endlocal

