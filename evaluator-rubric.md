# Evaluator Rubric

Use this rubric after implementation and before final acceptance.

**Change under review:** stack configuration for the .NET 8 WPF app (branch `import-code`, last commit `9ad3ffa Initial commit`).
Tracked file modifications: `AGENTS.md` (Platform Note), `init.sh` (real `dotnet.exe` restore/build/run commands), `.gitignore` (.NET build output ignores), `.github/workflows/verify.yml` (`windows-latest` + .NET setup). Untracked: full WPF app source.

| Category | Question | Score (0-2) | Notes |
| --- | --- | --- | --- |
| Correctness | Does the implemented behavior match the requested feature? | 2 | Stack correctly configured per `STACK.md` (.NET 8, WPF, `net8.0-windows`). `init.sh`, `verify.yml`, `.gitignore`, and `AGENTS.md` platform note are mutually consistent. |
| Verification | Did the required checks actually run, with evidence? | 2 | Verification run recorded in `claude-progress.md` (dotnet.exe restore: SUCCESS, dotnet.exe build --no-restore: SUCCESS 0 warnings 0 errors, dotnet.exe run --no-build: SUCCESS) and `feature_list.json` evidence field. |
| Scope discipline | Did the session stay inside the chosen feature scope? | 2 | Changes limited to stack configuration only; no unrelated feature work added. Matches `STACK.md`. |
| Reliability | Does the result survive restart or rerun without repair? | 2 | Standard startup path (`./init.sh`) confirmed passing end-to-end; restore 83ms, build 2.83s, all exit 0. |
| Maintainability | Is the code and documentation clear enough for the next session? | 2 | `STACK.md`, `AGENTS.md` platform note, `init.sh` document the stack; `feature_list.json`, `claude-progress.md`, and `session-handoff.md` all populated with current state, evidence, and next steps. |
| Handoff readiness | Can a fresh session continue work from repo artifacts only? | 2 | All handoff artifacts (`claude-progress.md`, `session-handoff.md`, `feature_list.json`) are complete with verified state, changes, risks, next best step, and commands. |

## Verdict

- [x] Accept
- [ ] Revise
- [ ] Block

## Required Follow-Up

- None required for stack configuration change. All verification evidence recorded and handoff artifacts complete.
- Next review trigger: when the "FF8 Memory Map" feature implementation begins and requires evaluation.
