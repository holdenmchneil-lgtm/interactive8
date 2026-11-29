# Stack Configuration

## Language
C#

## Version
.NET 8.0 (net8.0-windows)

## Framework
WPF (Windows Presentation Foundation)

## Build Tool
MSBuild via `dotnet` CLI (SDK-style project)

## Runtime
Windows-only (uses `ReadProcessMemory`/`WriteProcessMemory` via P/Invoke to `kernel32.dll`; targets `net8.0-windows`)

## Test Framework
None configured

## Commands
- **Install/Restore**: `dotnet restore`
- **Build/Verify**: `dotnet build --no-restore`
- **Run**: `dotnet run --no-build`
- **Publish (self-contained)**: `dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist`

## Environment
- Project lives on `C:\` (Windows filesystem)
- Builds with Windows .NET SDK (`dotnet.exe` from WSL or Git Bash)
- CI runs on `windows-latest` GitHub Actions runner