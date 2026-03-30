@echo off
setlocal
cd /d "%~dp0.."
dotnet clean "AiteProfiles.sln"
endlocal

