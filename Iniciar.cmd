@echo off
cd /d "%~dp0"
if exist "app\HexCompare.exe" (
  start "" "app\HexCompare.exe"
) else (
  dotnet run --project HexCompare.csproj --configuration Release
)
