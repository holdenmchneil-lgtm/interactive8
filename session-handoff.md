# Session Handoff

## Verified Now

- What is currently working:
  - Stack configuration for .NET 8 WPF application (net8.0-windows)
  - init.sh runs end-to-end: dotnet.exe restore (exit 0), dotnet.exe build --no-restore (exit 0, 0 warnings 0 errors), dotnet.exe run --no-build (exit 0)
  - Merged: PR #1 squash-merged into main as 7d75295 (2026-11-29); Verify workflow passing on main; local checkout sits on main
- What verification actually ran:
  - ./init.sh startup path verified; restore completed in 83ms; build elapsed 2.83s
  - Local dotnet.exe restore + dotnet.exe build --no-restore: SUCCESS (0 warnings, 0 errors)
  - CI Verify workflow for PR #1: pass in 40s — https://github.com/holdenmchneil-lgtm/interactive8/actions/runs/46255782534/job/141323953304

## Changed This Session

- Code or behavior added: None beyond stack configuration
- Infrastructure or harness changes:
  - AGENTS.md: added Windows-only .NET 8 WPF Platform Note
  - init.sh: replaced placeholder commands with dotnet.exe restore/build/run
  - .gitignore: added bin/, obj/, .vs/, *.user ignores
  - .github/workflows/verify.yml: switched to windows-latest with .NET 8 setup step
- Commit and PR plumbing (session 002):
  - Committed the .NET 8 WPF app source and stack configuration as e9d19c3 on branch feat/interactive8-app-baseline
  - Created origin branch main at 9ad3ffa (verify.yml triggers only on main) and opened PR #1 against it

## Broken Or Unverified

- Known defect: None known
- Unverified path: Full WPF app startup with display not headless-tested; run command exited quickly (WPF may require display)
- Risk for the next session: Memory addresses in Game\Ff8Addresses.cs are marked UNVERIFIED in code comments; verify against live FF8_EN.exe process before trusting
- Remote layout note: origin carries both master (default branch) and main at 9ad3ffa; PR #1 targets main so the Verify workflow runs on it

## Next Best Step

- Highest-priority unfinished feature: FF8 Memory Map
- Why it is next: feature_list.json marks it in_progress; memory addresses need verification against the live process
- What counts as passing: Memory offsets verified via "Probe game" dashboard in a live save; evidence recorded in claude-progress.md and feature_list.json
- What must not change during that step: Stack configuration and init.sh verification commands (do not alter VERIFY_CMD or run-on-linux assumptions)
- Starting point for feature work: main at 7d75295 (PR #1 squash-merged; https://github.com/holdenmchneil-lgtm/interactive8/pull/1)

## Commands

- Startup: ./init.sh
- Verification: dotnet.exe build --no-restore
- Focused debug command: dotnet.exe run --no-build (if display available)
