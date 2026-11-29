# AGENTS.md

This repository is designed for long-running coding-agent work. The goal is not
to maximize raw code output. The goal is to leave the repo in a state where the
next session can continue without guessing.

## Platform Note

**This is a Windows-only .NET 8 WPF application.** The project lives on `C:\`
(Windows filesystem) and must build with the Windows .NET SDK (`dotnet.exe`).
It uses `ReadProcessMemory`/`WriteProcessMemory` via P/Invoke to `kernel32.dll`
and targets `net8.0-windows`. Do not attempt to build or run on Linux.

- From WSL: use `dotnet.exe` (Windows SDK) — `dotnet` command works via WSL interop
- From Git Bash: use `dotnet.exe` directly
- CI runs on `windows-latest` GitHub Actions runner

## New Project Setup

Applies when STACK.md does not exist. Skip it in the project-template folder.
Complete it before the Startup Workflow.

1. Ask me: "Which language should this project use: Node.js, Java, Python, or
   something else?" Also ask about the version, framework and build tool.
   Stop and wait for my answer. Never guess or pick a default.
2. If the folder already has code, say what you detect and ask me to confirm.
3. Check that the tools are installed. Ask before installing anything.
4. Record my answers in STACK.md.
5. Set INSTALL_CMD, VERIFY_CMD and START_CMD in init.sh for that stack, add
   its build folders to .gitignore, and update .github/workflows/verify.yml
   if it exists.

## Startup Workflow

Before writing code:

1. Confirm the working directory with `pwd`.
2. Read `claude-progress.md` for the latest verified state and next step.
3. Read `feature_list.json` and choose the highest-priority unfinished feature.
4. Review recent commits with `git log --oneline -5`.
5. Run `./init.sh`.
6. Run the required smoke or end-to-end verification before starting new work.

If baseline verification is already failing, fix that first. Do not stack new
feature work on top of a broken starting state.

## Working Rules

- Work on one feature at a time.
- Do not mark a feature complete just because code was added.
- Keep changes within the selected feature scope unless a blocker forces a
  narrow supporting fix.
- Do not silently change verification rules during implementation.
- Prefer durable repo artifacts over chat summaries.

## Required Artifacts

- `feature_list.json`: source of truth for feature state
- `claude-progress.md`: session log and current verified status
- `init.sh`: standard startup and verification path
- `session-handoff.md`: optional compact handoff for larger sessions

## Definition Of Done

A feature is done only when all of the following are true:

- the target behavior is implemented
- the required verification actually ran
- evidence is recorded in `feature_list.json` or `claude-progress.md`
- the repository remains restartable from the standard startup path

## Milestone Handoff

At every milestone, update `session-handoff.md` so another agent can continue
from repo files alone. Read `session-handoff.md` at startup to understand the
current verified state, what changed, what is broken or unverified, the next
best step, and the commands to run.

## End Of Session

Before ending a session:

1. Update `claude-progress.md`.
2. Update `feature_list.json`.
3. Record any unresolved risk or blocker.
4. Commit with a descriptive message once the work is in a safe state.
5. Leave the repo clean enough for the next session to run `./init.sh`
   immediately.