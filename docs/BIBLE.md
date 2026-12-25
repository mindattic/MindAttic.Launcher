---
codex: 1
project: MindAttic.Launcher
code: M.LNCH
layer: bible
status: living
updated: 2026-12-25
---

# MindAttic.Launcher — Project Bible
> Single source of truth for what MindAttic.Launcher IS, is NOT, and the rules that keep it coherent.
> [overview.md](overview.md) says how it behaves; this says how to think about the system.

## 1. The one sentence {#M.LNCH-§1}
MindAttic.Launcher is a single Windows console binary (`MindAttic.Launcher.exe`) that is the front door to the
MindAttic workspace: an interactive [Spectre.Console](https://spectreconsole.net/) menu plus a small set of CLI
sub-commands that ask the Orchestrator daemon to start agent CLIs, commit/push repos, start releases and publishes,
and back the workspace up locally.

## 2. The product promise {#M.LNCH-§2}
- Pick a project, then an agent CLI (Claude/Codex/Gemini/Kimi), and the Orchestrator daemon starts that CLI at the
  project's folder on the session's login. The provider choice is per-launch and never saved.
- One menu (or `MindAttic.Launcher.exe commit`) commits and pushes one or every roster project, with a generated
  message when none is given and a ticket for every commit.
- A local backup: a robocopy snapshot of the workspace root, `sqlite3` dumps of the configured SQLite databases and a
  zip of `%APPDATA%\MindAttic`, in a dated folder under `R:\Backup\MindAttic`. Nothing is uploaded, and nothing
  schedules it: it runs from the Backup menu or the `backup` command.
- Restore from that folder (`restore`), and a new-machine `bootstrap` (prerequisites, clone every `wip`-tagged repo,
  restore the newest reachable backup).
- A roster that follows GitHub: repos tagged `wip`, plus the repos of the second root `D:\Projects\GunGreenEyes`.
- Settings that round-trip through [MindAttic.Vault](https://github.com/mindattic/MindAttic.Vault) and keep keys this
  version doesn't model.

## 3. What it is NOT {#M.LNCH-§3}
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

## 4. Architecture canon {#M.LNCH-§4}
A single-file, self-contained `win-x64` exe when released. Spectre.Console.Cli routes `args` to the default
interactive menu or to a named sub-command. Menus call services; services own the external processes and files.

```
                              args
                               |
                   Spectre.Console.Cli (Program.cs)
                               |
      (default)        host, commit, backup, restore, bootstrap,
          |            adopt-repos, version, azure (leftover)
   MainMenuCommand              Commands/*
          |                          |
       Menus/* ------------> Services/* ------> git, wt, robocopy, sqlite3, winget,
       (Spectre UI)           (logic + IO)      release-app.ps1, MindAttic.Deploy
          |                          |
        Ui/*                         +-------> EngineApi --> Orchestrator daemon (starts CLIs)
          |
      Models/* (Project, AgentProvider, AppSettings) <--> SettingsStore <--> MindAttic.Vault
```

### 4.1 Projects
- `MindAttic.Launcher/MindAttic.Launcher.csproj` — the exe (`net10.0-windows`). Its whole-number `Version` is bumped
  by the pre-commit hook on every commit.
- `MindAttic.Launcher.Tests/MindAttic.Launcher.Tests.csproj` — NUnit 4 test project.
- `run.ps1` — the run menu over the shared `deploy-lib.ps1`: Redeploy publishes Release flat to
  `R:\Apps\MindAttic.Launcher` (MAT-T550) and writes `repo.path` beside the exe; Run Debug runs the repo's Debug
  build; Run Release starts the deployed exe; `-WaitPid` backs the in-app Redeploy.

### 4.2 Domain model — NOUNS (`MindAttic.Launcher/Models/`)
- **Project** (`Models/Project.cs`) — a managed repo: `Name`, `Path`, `RepoUrl`, tab alias/color/scheme,
  `RunCommand`, `Databases`, `SqliteDatabases`, `[JsonExtensionData] Extra`. `TabTitle` strips a dot-prefix
  (e.g. `MindAttic.`) once another roster project shares it. It carries no provider.
- **AgentProvider** (`Models/AgentProvider.cs`) — a launchable agent: `Key`, `Name`, `RunCommand`, `Extra`.
- **AppSettings** (`Models/AppSettings.cs`) — the persisted root: Windows Terminal settings path, `AgentProviders`,
  `Projects`, `DiscoveryIgnore`, time limits, `Extra`.

### 4.3 Key services — VERBS (`MindAttic.Launcher/Services/`)
- **SettingsStore** — load/save `AppSettings` via Vault; one-time legacy-file seed; drops retired keys.
- **SetupConfig** — the machine's setup (`setup.json` and environment): owner, topic, workspace, Temp and Release
  folders.
- **TopicRepoSync** / **GitHubTopicRepos** / **ProjectRoster** / **ProjectDiscovery** — which repos are in the roster.
- **MissingRepoClone** — clone a roster repo that isn't on this machine through `clone-repo.ps1`.
- **AgentProviderRegistry** — the configured or default provider list (Claude, Codex, Gemini, Kimi).
- **EngineApi** — the Orchestrator daemon's Engine API: start a CLI or a command line.
- **WindowsTerminalLauncher** / **WindowsTerminalSchemes** — the `wt` tabs the Launcher opens itself, the pipe to an
  embedding dashboard, and the idempotent scheme splice.
- **GitService** / **WorkspaceCommitter** — status, commit and push, each commit aligned to a MindAttic.Tickets ticket.
- **ShipTargets** — what each repo can release or publish.
- **BackupService** / **SqliteBackupService** / **AppDataBackupService** — the local backup;
  **SqliteRestoreService** and `AppDataBackupService.Restore` — the restore half.
- **PrerequisiteService** / **WorkspaceCloneService** — what `bootstrap` installs, clones and pulls.
- **ClaudeAccounts** / **AccountScope** / **ClaudeAccountResolver** — which login a session runs on.

`TitlePinner`, `RemoteControlBroadcaster` and `ClaudeStatusService` are still in the tree but nothing runs them.

## 5. The Laws {#M.LNCH-§5}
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

## 6. Verified state {#M.LNCH-§6}
Evidence (2026-12-25, `net10.0-windows`):
- **Build:** `dotnet build` succeeds (`TreatWarningsAsErrors=true`, `Nullable=enable`).
- **Tests:** not run for this revision; the NUnit 4 project is `MindAttic.Launcher.Tests/`.
- **Deployed:** `R:\Apps\MindAttic.Launcher\MindAttic.Launcher.exe` exists. It can be older than main: it changes only
  on a Redeploy.
- See [USER_STORIES.md](USER_STORIES.md) for the per-capability status and verifying test names.

## 7. Active frontier {#M.LNCH-§7}
- The finish line is [RELEASE.md](RELEASE.md); the whole product is [SPEC.md](SPEC.md).
- Where the code lags this document: Azure leftovers still to remove (M.LNCH-T216, M.LNCH-T232, M.LNCH-T275), the
  Orchestrator row still looks for the old dashboard exe (M.LNCH-T258), and known defects M.LNCH-T277 (damaged
  settings file), M.LNCH-T278 (menu starts skip the pull) and M.LNCH-T279 (stale Scheduled Backup screen).
- Open RFC: [`rfc/0001-testable-menus.md`](rfc/0001-testable-menus.md) — make the interactive menu flows testable
  (closes [M.LNCH-US-A5](USER_STORIES.md)).

## 8. Quality bar {#M.LNCH-§8}
A feature is done (`✅`) only when:
1. It builds clean under `TreatWarningsAsErrors=true` with nullable enabled.
2. Pure logic (parsing, path/SQL/command composition, resolution, allocation, idempotency) is covered by an NUnit
   test, and that test is green.
3. External-process invocations are factored into a pure, testable seam (injectable runner / predicate / enumerator)
   so the decision is tested even when the process isn't run.
4. The capability's story in [USER_STORIES.md](USER_STORIES.md) cites the verifying test. Anything proven only by
   hand stays `🟡`.

## 9. Glossary {#M.LNCH-§9}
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
