AUTHORITATIVE - full detail in docs/BIBLE.md
<!-- generatedFrom: M.LNCH-bible -->

# MindAttic.Launcher (MCO) - Bible digest

## The one sentence (#M.LNCH-§1)
MindAttic.Launcher is a single Windows console binary (`MindAttic.Launcher.exe`) that is the front door to the
MindAttic workspace: an interactive [Spectre.Console](https://spectreconsole.net/) menu plus a small set of CLI
sub-commands that ask the Orchestrator daemon to start agent CLIs, commit/push repos, start releases and publishes,
and back the workspace up locally.

## What it is NOT (#M.LNCH-§3)
- NOT an agent. No code path calls an LLM or references an LLM SDK.
- NOT the owner of a CLI's life. Only the Orchestrator daemon starts, restarts or stops an agent CLI; the Launcher
  asks it, and starts none itself when it isn't answering.
- NOT a deploy engine. Its Release and Publish rows only start `release-app.ps1`, **MindAttic.Deploy** or a `/publish`
  agent tab. It owns no build or upload pipeline and keeps no per-project deploy state.
- NOT cross-platform. It targets `net10.0-windows` / `win-x64` and uses Windows Terminal (`wt`), `robocopy` and, for
  SQLite backups, `sqlite3`.
- NOT a settings editor. Settings are edited in MindAttic.Vault.Desktop; the Launcher opens it.
- NOT a graphical app. It is a console program, not WPF, so the Electron rewrite of the WPF apps (MAT-T732) has no
  Launcher part: no Electron version of the Launcher exists or is planned.

## The Laws (#M.LNCH-§5)
This project **inherits** the org-wide laws in
[`MindAttic.HouseRules.md`](../../MindAttic.HouseRules.md) by reference — they are not restated here.
The directly load-bearing inherited laws for this repo:
- [HOUSE-LAW-1](../../MindAttic.HouseRules.md#HOUSE-LAW-1) — whole-number versioning (major only).
- [HOUSE-LAW-3](../../MindAttic.HouseRules.md#HOUSE-LAW-3) — credentials resolve through MindAttic.Vault, never
  hard-coded.
- [HOUSE-LAW-6](../../MindAttic.HouseRules.md#HOUSE-LAW-6) — one engine, many front doors (menu and sub-commands
  share the same services).
- [HOUSE-LAW-8](../../MindAttic.HouseRules.md#HOUSE-LAW-8) — done is verified, not asserted (every `✅` in
  [USER_STORIES.md](USER_STORIES.md) cites a test).
- [HOUSE-LAW-9](../../MindAttic.HouseRules.md#HOUSE-LAW-9) — `psst` only on explicit request.

Project-specific laws:

### {#M.LNCH-LAW-1} A failed external command fails loudly, never silently.
An explicit `--provider` that doesn't resolve, an empty `RunCommand`, or a missing project is a distinct non-zero
exit code (4 / 2 / 1), not a quiet fallback to a default — hiding the mistake would start the wrong agent.
(`Commands/HostAgentCommand.cs`.)

### {#M.LNCH-LAW-2} Settings round-trip is loss-free.
Every model that Vault persists carries `[JsonExtensionData] Extra` so keys a sibling tool wrote, or a future schema
adds, survive a Save instead of being silently dropped. The only keys removed are the ones listed in
`AppSettings.RetiredKeys`, and each project's `sqlServer`. (`Models/`, `Services/SettingsStore.cs`.)

### {#M.LNCH-LAW-3} A backup means a real database backup, not a file copy.
robocopy snapshotting a live database file is not a backup, so backup also runs `sqlite3 .dump` for each configured
SQLite database, beside the file snapshot and the `%APPDATA%\MindAttic` zip (Vault settings and credentials).
`restore` and `bootstrap` consume exactly this layout. (`Services/SqliteBackupService.cs`,
`Services/BackupService.cs`, `Services/AppDataBackupService.cs`.)

### {#M.LNCH-LAW-4} Windows Terminal edits are idempotent splices.
Writing a `MindAttic-<Name>` scheme into WT `settings.json` returns the contents unchanged if a scheme with that name
already exists — never duplicating or clobbering the user's WT config. (`Services/WindowsTerminalSchemes.cs`.)

### {#M.LNCH-LAW-5} Orchestration only; no agent, no LLM here.
This binary asks for agent CLIs to be started; releases and publishes are run by `release-app.ps1` and
MindAttic.Deploy, which its rows only start (`Services/ShipTargets.cs`). No code path links an LLM SDK, makes an LLM
API call, or owns an FTP/deploy pipeline.

## Glossary (#M.LNCH-§9)
- **Workspace root** — `D:\Projects\MindAttic` unless the machine's setup names another: the folder holding every
  MindAttic repo.
- **Extra root** — `D:\Projects\GunGreenEyes`, a second folder of repos, outside the topic filter.
- **Roster** — the `Projects` list in settings, filtered by the GitHub topic.
- **Provider** — a launchable agent CLI (`AgentProvider.RunCommand`, e.g. `claude`, `codex`).
- **Daemon** — `MindAttic.Orchestrator.Daemon.exe`, the only process that starts or stops an agent CLI.
- **Host** — the `host` sub-command: resolves a folder, provider and login, then asks the daemon to start the CLI.
- **Discovery** — the startup scan for git repos not yet in the roster.
- **Vault** — MindAttic.Vault, the `%APPDATA%\MindAttic\...` settings and secret store.
- **Scheme** — a `MindAttic-<Name>` Windows Terminal color scheme (shared ANSI palette, per-project background).
- **Sibling repo** — another repo under the workspace root (e.g. MindAttic.Deploy).

## Status index (docs/USER_STORIES.md)
- done: 29
- partial: 6
- planned: 3

