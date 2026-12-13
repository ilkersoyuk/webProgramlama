@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"
set "DOTNET=%USERPROFILE%\.dotnet10\dotnet.exe"
if not exist "%DOTNET%" set "DOTNET=dotnet"
set "DOTNET_ROOT=%USERPROFILE%\.dotnet10"
set "ASPNETCORE_ENVIRONMENT=Development"
set "PROJECT="
for /r "%~dp0" %%F in (*.csproj) do (
  findstr /c:"Microsoft.NET.Sdk.Web" "%%F" >nul 2>&1 && set "PROJECT=%%F"
)
if not defined PROJECT (
  echo Web projesi bulunamadi.
  pause
  exit /b 1
)
echo PatiTakip: http://localhost:5080
echo Durdurmak icin Ctrl+C tuslarina basin.
"%DOTNET%" run --project "%PROJECT%" --no-launch-profile --urls http://localhost:5080
if errorlevel 1 pause
