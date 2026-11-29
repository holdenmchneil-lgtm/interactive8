# Project Template

## Summary

A reusable project template for long-running coding-agent work. Provides standardized workflows, artifacts, and conventions so that any coding agent (Codex, Claude Code, OpenHands, etc.) can pick up a project and continue without guessing. Based on the [learn-harness-engineering](https://github.com/walkinglabs/learn-harness-engineering) course materials by WalkingLab.

---

## What This Template Provides

### Agent Workflow Conventions (`AGENTS.md`)
- **New Project Setup** — Interactive stack selection (Node.js, Java, Python, or other) with version, framework, and build tool detection; records choices in `STACK.md` and configures `init.sh`, `.gitignore`, and CI accordingly.
- **Startup Workflow** — Standard 6-step session initialization: verify directory, read progress log, pick highest-priority feature, review recent commits, run `./init.sh`, run verification.
- **Working Rules** — Single-feature focus, evidence-based completion, scope discipline, durable artifacts over chat summaries.
- **Required Artifacts** — `feature_list.json` (source of truth), `claude-progress.md` (session log), `init.sh` (startup/verify), `session-handoff.md` (milestone handoff).
- **Definition of Done** — Behavior implemented, verification run with evidence recorded, repository restartable from standard path.
- **Milestone Handoff** — Update `session-handoff.md` at every milestone so another agent can continue from repo files alone.
- **End of Session** — Update progress log and feature list, record risks, commit cleanly, leave repo runnable.

### Standardized Artifacts
| File | Purpose |
|------|---------|
| `feature_list.json` | Feature registry with priority, status, verification steps, and evidence. Starts empty — each project adds its own features. |
| `claude-progress.md` | Agent-agnostic session progress log (filename is a historical convention). Records verified state, session goals, completed work, verification evidence, commits, risks, and next steps. |
| `init.sh` | Standard startup script. Runs `INSTALL_CMD`, `VERIFY_CMD`, and prints `START_CMD`. Projects replace the placeholder commands (`true`/`false`/`true`) with stack-specific ones. |
| `session-handoff.md` | Compact handoff template: verified state, changes, broken/unverified items, next best step, and commands. |
| `clean-state-checklist.md` | 6-item checklist to verify repo is ready for the next session. |
| `evaluator-rubric.md` | 6-category rubric (Correctness, Verification, Scope Discipline, Reliability, Maintainability, Handoff Readiness) with Accept/Revise/Block verdict. |
| `STACK.md` | *(Created during New Project Setup)* Records chosen language, version, framework, build tool, and configured commands. |

### Configuration Files
- **`CLAUDE.md`** — Single line: `@AGENTS.md` (delegates to the shared instructions).
- **`.gitignore`** — Ignores `.env`, `.env.*`, `*.local.md`, `*.jsonl` by default; projects add stack-specific build folders during setup.
- **`.github/workflows/verify.yml`** — GitHub Actions workflow running on push to `main` and pull requests. Checks out code and runs `./init.sh`. Requires `contents: read` permission. Fails on purpose for unconfigured projects (since `VERIFY_CMD=(false)`).

### License
- **`harness-LICENSE`** — MIT License, copyright WalkingLab (from the source repository).

---

## Origin

This template is derived from the **English templates** in [`docs/en/resources/templates`](https://github.com/walkinglabs/learn-harness-engineering/tree/main/docs/en/resources/templates) of the [walkinglabs/learn-harness-engineering](https://github.com/walkinglabs/learn-harness-engineering) repository (MIT License, copyright 2025 WalkingLab).

Modifications made to the original templates:
- `feature_list.json`: `"features"` set to empty array (projects add their own).
- `init.sh`: `INSTALL_CMD=(true)`, `VERIFY_CMD=(false)`, `START_CMD=(true)` with comment that each project must replace them.
- `AGENTS.md`: Added **Milestone Handoff** section (update `session-handoff.md` at every milestone) and **New Project Setup** section (interactive stack configuration).
- `CLAUDE.md`: Created with single line `@AGENTS.md`.
- `.gitignore`: Added standard ignores for local config and logs.
- `.github/workflows/verify.yml`: Created with CI that runs `./init.sh` on push/PR to `main`.
- `harness-LICENSE`: Copied from source repository LICENSE.

---

## Usage

### As a GitHub Template
Click **"Use this template"** on GitHub to create a new repository pre-populated with these files.

### Manual Setup
```bash
git clone https://github.com/holdenmchneil-lgtm/project-template my-project
cd my-project
# Remove .git and re-init if you want a clean history
# rm -rf .git && git init
```

### First Session (New Project Setup)
When you open the project for the first time, the agent will:
1. Detect that `STACK.md` does not exist.
2. Ask you to choose a language (Node.js, Java, Python, or other), version, framework, and build tool.
3. Record your answers in `STACK.md`.
4. Configure `INSTALL_CMD`, `VERIFY_CMD`, `START_CMD` in `init.sh`.
5. Add stack-specific build folders to `.gitignore`.
6. Update `.github/workflows/verify.yml` if needed (e.g., for Java/Python setup steps).

After setup, the standard **Startup Workflow** applies for every session.

---

## License

MIT License — see `harness-LICENSE` for full text. Copyright (c) 2025 WalkingLab (original templates); modifications copyright their respective contributors.