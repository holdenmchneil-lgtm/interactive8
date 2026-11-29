@echo off
REM Builds a single self-contained Interactive8.exe (no .NET install needed to run it).
REM Requires the .NET 8 SDK on the machine doing the build.
dotnet publish -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist
echo.
echo Done. Run dist\Interactive8.exe
pause