@echo off
setlocal
cd /d "%~dp0.."
dotnet build "AiteProfiles.sln" -c Debug
endlocal

