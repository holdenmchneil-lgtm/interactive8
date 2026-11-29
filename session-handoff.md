# Session Handoff

## Verified Now

- What is currently working:
  - Stack configuration for .NET 8 WPF application (net8.0-windows)
  - init.sh runs end-to-end: dotnet.exe restore (exit 0), dotnet.exe build --no-restore (exit 0, 0 warnings 0 errors), dotnet.exe run --no-build (exit 0)
- What verification actually ran:
  - ./init.sh startup path verified; restore completed in 83ms; build elapsed 2.83s

## Changed This Session

- Code or behavior added: None beyond stack configuration
- Infrastructure or harness changes:
  - AGENTS.md: added Windows-only .NET 8 WPF Platform Note
  - init.sh: replaced placeholder commands with dotnet.exe restore/build/run
  - .gitignore: added bin/, obj/, .vs/, *.user ignores
  - .github/workflows/verify.yml: switched to windows-latest with .NET 8 setup step

## Broken Or Unverified

- Known defect: None known
- Unverified path: Full WPF app startup with display not headless-tested; run command exited quickly (WPF may require display)
- Risk for the next session: Memory addresses in Game\Ff8Addresses.cs are marked UNVERIFIED in code comments; verify against live FF8_EN.exe process before trusting

## Next Best Step

- Highest-priority unfinished feature: FF8 Memory Map
- Why it is next: feature_list.json marks it in_progress; memory addresses need verification against the live process
- What counts as passing: Memory offsets verified via "Probe game" dashboard in a live save; evidence recorded in claude-progress.md and feature_list.json
- What must not change during that step: Stack configuration and init.sh verification commands (do not alter VERIFY_CMD or run-on-linux assumptions)

## Commands

- Startup: ./init.sh
- Verification: dotnet.exe build --no-restore
- Focused debug command: dotnet.exe run --no-build (if display available)
