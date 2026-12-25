# MindAttic.Launcher

One Windows console for a whole workspace of repos: start Claude, Codex, Gemini or Kimi on any project, commit and push everything at once, start releases and publishes, and back up the workspace locally.

![C#](https://img.shields.io/badge/C%23-.NET%2010-512BD4) ![Platform](https://img.shields.io/badge/platform-Windows%20x64-0078D6) ![UI](https://img.shields.io/badge/UI-Spectre.Console-informational) ![Tests](https://img.shields.io/badge/tests-NUnit%204-green) ![Status](https://img.shields.io/badge/status-active-brightgreen)

```text
 MindAttic Launcher — choose an action:    (items from MainMenuCommand.cs)

 > Open Project Tab              select a project, then pick which agent CLI to open it with
   Release & Publish             release apps locally, publish sites, apps and mods online
   Commit and sync               commit and push changes per project or across all
   Tickets                       open tickets, repo status and ticket-log checks across the workspace
   Backup                        back up MindAttic to R:\Backup\MindAttic
   Scheduled Backup              status and toggle for the nightly backup task   (stale, M.LNCH-T279)
   Azure                         kickstart sleeping Azure web apps and their databases   (leftover, see below)
   Orchestrator                  the dashboard: every session, the token budget and pace, the ticket queue
   Open settings                 in MindAttic Vault: agent CLIs and models, keys, roster, terminal
   Open Command Prompt (Admin)   open cmd as Administrator at the workspace root
   Open PowerShell (Admin)       open PowerShell as Administrator at the workspace root
   Redeploy                      rebuild and reload this console; other tabs are untouched

   Quit                          close this menu (other tabs are untouched)
```

A single `MindAttic.Launcher.exe` (`net10.0-windows`, `win-x64`) built on [Spectre.Console](https://spectreconsole.net/): one interactive menu plus the `host`, `commit`, `backup`, `restore`, `bootstrap`, `adopt-repos` and `version` sub-commands. It is a console app, not WPF, so no Electron version of it exists or is planned.

## Scope

The complete product, built and still to build, is in [SPEC.md](SPEC.md): every epic, feature and story with its ticket. The current finish line is [RELEASE.md](RELEASE.md).

## Why

- Go from "I want to work on that repo" to a live agent session in a few keystrokes: pick a project, pick an agent.
- Switch agents freely: the choice is never saved, so every session starts from a fresh pick.
- Commit and push every dirty repo in one pass, with a commit message written for you when you do not give one.
- Get a backup you can restore: a `robocopy` snapshot of the workspace, `sqlite3 .dump` text of every configured SQLite database and a zip of the MindAttic settings, in one dated folder.
- New repos announce themselves: a repo found on disk and tagged `wip` is offered for the roster at startup.

It is not an agent: it never calls an LLM SDK or an LLM API.

## Quick start

Prerequisites: Windows, the .NET 10 SDK, Windows Terminal (`wt`), at least one agent CLI (`claude`, `codex`, `agy` or `kimi`), the MindAttic.Orchestrator daemon (only it starts CLIs), `robocopy` and, if a project lists a SQLite database, `sqlite3`.

```powershell
git clone https://github.com/mindattic/MindAttic.Launcher.git
cd MindAttic.Launcher
powershell -NoProfile -ExecutionPolicy Bypass -File run.ps1 -Redeploy
```

`setup.ps1` (or `setup.bat`) does a first-time setup of a checkout: prerequisites, commit hooks, workspace root, deploy, an optional desktop shortcut, and an offer to run `bootstrap`.

`run.ps1` is the run menu over the shared `deploy-lib.ps1` (M.LNCH-T145). `run.bat` beside it opens the same menu on a double-click:

| Switch | What it does |
|---|---|
| `-Redeploy` | publishes Release (self-contained single-file `win-x64`) flat into `R:\Apps\MindAttic.Launcher` (MAT-T550) and writes `repo.path` beside the exe; Debug is not deployed |
| `-RunDebug` | runs the repo's Debug build in that console, passing extra arguments through |
| `-RunRelease` | starts the deployed exe |
| `-DryRun` | only prints |
| `-WaitPid <pid>` | the in-app Redeploy: waits for that menu to exit, redeploys, then runs a per-build copy under `Run\` |

## Sessions and logins

At startup, without `--account <email>`, the menu asks once who is using it (from the Orchestrator's current members, when it has any). `--account` scopes the whole Launcher to that Claude login, signing it in first when it isn't yet; an unknown or unsigned account exits `1`. Every Claude CLI the session opens runs on that login, and the menu's window title carries its initials.

## Interactive menu

Before the first menu paint, the Launcher fills in missing repo URLs from each checkout's `origin`, reads the `wip`-tagged repos from GitHub, follows renamed repos, and offers new repos for the roster (see [The roster](#the-roster)). It warns when the running build is older than the latest commit in its repo.

| Item | What it does |
|---|---|
| Open Project Tab | `OpenProjectMenu`: a project, then an agent CLI, then the project's actions. |
| Release & Publish | Release all apps (or dry run), Publish all sites and apps, or publish one. See [Releases and publishing](#releases-and-publishing). |
| Commit and sync | `CommitMenu`: commit and push one project or all, with an optional message. |
| Tickets | `TicketsMenu`: open tickets, each repo's local-only work and GitHub state, and the ticket-log checks. Read-only. |
| Backup | `BackupMenu`: see [Backup](#backup). |
| Scheduled Backup | See [Nothing schedules the backup](#nothing-schedules-the-backup). |
| Azure | Leftover, see [Azure leftovers](#azure-leftovers). |
| Orchestrator | Starts `MindAttic.Orchestrator.Desktop.exe`, else `MindAttic.Orchestrator.exe`, from `<Release folder>\MindAttic.Orchestrator` or `%LOCALAPPDATA%\Programs\MindAttic.Orchestrator`. Both are old names: today's dashboard is `MindAttic.SideBar\Electron\MindAttic.SideBar.Electron.exe`, and `MindAttic.Orchestrator.exe` is a copy of the headless daemon, so this row opens no dashboard on a current install (repointing it is open, M.LNCH-T258). |
| Open settings | Opens MindAttic.Vault.Desktop at the Launcher's settings. |
| Open Command Prompt / PowerShell (Admin) | An elevated Windows Terminal tab at the workspace root (UAC); inside the dashboard, the dashboard is asked to host it. |
| Redeploy | Starts `run.ps1 -WaitPid <this pid>` in a new tab and exits, because Windows locks a running exe. |

### Open Project Tab

The list has **General Prompt** (a CLI at the workspace root), **Search…** (part of a name; several words must all match), and the roster grouped by dot-prefix. Repos tagged `wip` that are not on this machine are listed too. Picking a project asks which agent, then:

| Item | What it does |
|---|---|
| Start Editing | Asks the Orchestrator daemon to start that CLI for the project on the session's login. |
| Run Command | Runs the project's `RunCommand` in a tab. |
| Release / Release (dry run) | For repos that can be released locally. |
| Publish `<slug>` / Publish mod | For repos with something to put online. |
| Settings | Opens MindAttic.Vault.Desktop at this project's entry. |

A project folder that is missing or empty is cloned first (see [Repos not on this machine yet](#repos-not-on-this-machine-yet)).

## What actually opens

**Agent CLIs** (Start Editing, General Prompt, Publish mod): the Launcher opens no terminal of its own. It sends `engine.cli.start` to the Orchestrator daemon (`Services/EngineApi.cs`), which starts the CLI, owns it and its restarts, and decides where it shows. If the daemon refuses or isn't answering, the Launcher says so, names `MindAttic.Orchestrator.Daemon.exe`, and starts nothing. These menu starts don't pull the repo first (M.LNCH-T278).

**Run Command, Release and Publish** tabs: a Windows Terminal tab (`wt`) with the project's tab color and scheme. When the Launcher runs inside the dashboard's Terminals panel (`MINDATTIC_ORCHESTRATOR_TERMINALS` is set), the tab goes to the dashboard instead, or to the daemon if the dashboard has closed.

## Commands

Declared in `MindAttic.Launcher/Program.cs`, implemented in `MindAttic.Launcher/Commands/`.

| Command | Behavior | Exit codes |
|---|---|---|
| (none) | The interactive menu; takes `--account <email>`. | `0`; `1` bad or unsigned `--account` |
| `host` | Asks the daemon to start an agent CLI. | below |
| `commit` | Commits and pushes one project or all. | `0` all clean or pushed; `1` at least one failure |
| `backup` | Non-interactive backup; `--keep <N>`. | `0` ok; `1` partial failure |
| `restore` | Restores AppData and SQLite from a dated backup; `--from <FOLDER>`. | `0` ok; `1` partial failure; `2` bad `--from` |
| `bootstrap` | New-machine setup. | `0` ok; `1` partial failure |
| `adopt-repos` | Run once by `setup.ps1`: tags every non-archived GitHub repo the token sees with `wip`. Takes a token from `--token-env <NAME>` (default `MINDATTIC_GITHUB_TOKEN`) when none is stored. | `0` ok; `1` no token, or a repo could not be tagged |
| `azure kickstart`, `azure export` | Leftovers, see [Azure leftovers](#azure-leftovers). | |
| `version` (alias `--version`) | Version and exe path. | `0` |

### host

```powershell
MindAttic.Launcher.exe host --name MindAttic.Vault --provider Claude
```

Options:

- `--name <NAME>`: project name from settings (optional with `--path`).
- `--path <PATH>`: any folder instead of a roster project; wins over `--name`.
- `--title <TITLE>`: title (defaults to `--name`, `General` for the workspace root, or the folder name).
- `--provider <PROVIDER>`: provider key; omitted means the first-listed provider.
- `--model <ID>`: model for this session only.
- `--prompt <PROMPT>`: the agent's first prompt.
- `--config-dir <DIR>` / `--account <EMAIL>`: the Claude login to run under. With neither, a Claude start asks which signed-in login when there is more than one.
- `--agent <ID>`: agent id to carry into the CLI's environment.
- `--resume <SESSION>`: resume that Claude conversation; `--prompt` is ignored.

It clones a missing roster repo, runs `git pull --ff-only` in a git folder (a failure is shown and doesn't stop the start), starts Prose's Hub for Prose, asks the daemon, and exits.

Exit codes: `0` the daemon started it; `1` unknown `--name`; `2` empty `RunCommand`; `3` the daemon refused or isn't answering; `4` unknown `--provider`; `5` `--account` isn't a signed-in login; `6` cloning failed; `64` neither `--name` nor `--path`, or a bad `--resume`.

### commit

```powershell
MindAttic.Launcher.exe commit
MindAttic.Launcher.exe commit --project MindAttic.Vault --message "Fix readme"
```

`-p`, `--project <PROJECT>` limits it to one project; `-m`, `--message <MESSAGE>` sets the message, else one is generated from the changed files. For each repo it skips a clean one, then `git add -A`, commits and pushes. Prose's local agent state (`.prose/agent-session.json*`, `agent-queue.json*`, `quicksave.md`, `archive/`) is never staged. A push rejected because the remote moved is rebased (`git pull --rebase --autostash`) and pushed again; a conflicting rebase is aborted and reported. A clean repo still ahead of its upstream is pushed. A repo archived on GitHub is reported as "kept local", not as a failure.

Every commit is aligned to a [MindAttic.Tickets](https://github.com/mindattic/MindAttic.Tickets) ticket. A message naming one of the repo's tickets is used as-is. Otherwise a closed ticket is created from the message, its ID appended, and the repo's `docs/USER_STORIES.md` view rewritten into the same commit; if the commit fails, that ticket is marked `wont-do`. A repo missing from the ticket database fails without committing. The Commit and sync menu runs the same engine.

## Backup

The backup is local. It goes to `<Temp folder>\Backup\MindAttic\<yyyy-MM-dd>` (on this machine `R:\Backup\MindAttic`), or the first free `<date>_a` to `_z`. Nothing is uploaded.

| What | How | Where in the dated folder |
|---|---|---|
| The workspace root (`D:\Projects\MindAttic`) | `robocopy /E`, without `Library, Temp, Logs, obj, bin, Build, Builds, node_modules, .vs, .idea, .git` or `*.log, *.tmp` | the folder itself |
| Each project's `SqliteDatabases` | `sqlite3 -readonly <file> .dump`, never creating a missing file | `Databases\SQLite\<project>\<db>.sql` |
| `%APPDATA%\MindAttic` (Vault settings and credentials) | zip | `AppData.zip` |

Git history is not in it (`.git` is excluded), and neither is the extra root `D:\Projects\GunGreenEyes`.

The Backup menu shows what it will copy and asks first. `backup` is the same without questions, runs the databases and the zip before the long file copy, and keeps the PC awake:

```powershell
MindAttic.Launcher.exe backup
MindAttic.Launcher.exe backup --keep 30
```

`--keep <N>` prunes dated folders beyond the newest N dates, and only after a run with no failures.

### Nothing schedules the backup

The Launcher registers no scheduled task, and MindAttic.Scheduler dropped its `Launcher.NightlyBackup` job on 2026-12-01 (M.SCHD-T134). A backup happens only when someone runs one. The Scheduled Backup screen still says the nightly job lives in MindAttic.Scheduler, which is out of date (M.LNCH-T279); it also offers to delete a task an earlier Launcher registered.

### restore

```powershell
MindAttic.Launcher.exe restore --from R:\Backup\MindAttic\<date>
```

Restores `AppData.zip`, then each SQLite dump back to the file the roster lists for that project.

### bootstrap

```powershell
MindAttic.Launcher.exe bootstrap
MindAttic.Launcher.exe bootstrap --workspace-root D:\Projects\MindAttic --skip-optional
```

`--workspace-root <PATH>` is where to clone (prompted when not passed; the default is the setup's workspace root); `--from <FOLDER>` picks the backup (default: the newest reachable); `--skip-optional` skips the optional dev tools. In order, it: installs its prerequisites with `winget` (`sqlcmd`, and the Azure CLI, a leftover); offers optional tools (Notepad++, Node, VS Code, Visual Studio, SSMS, Claude desktop, Antigravity); installs the agent CLIs (Claude Code, Codex, Antigravity, Kimi); restores `AppData.zip` first, because the GitHub token and roster live there; clones every `wip`-tagged repo and pulls (`--ff-only`) those present; then restores the SQLite dumps.

## The roster

The roster is the `Projects` list in settings, shown only for repos tagged with the GitHub topic `wip`. Tagging or untagging a repo moves it in or out on the next launch; untagging hides it without deleting its settings entry. With no GitHub token, or when GitHub can't be read, the roster is shown unfiltered with a notice. An archived repo is never listed, and the Launcher removes its stale topic when the token may.

**Extra root.** `D:\Projects\GunGreenEyes` is fixed in code (`ExePath.ExtraWorkspaceRoots`). Its repos are offered at startup whether or not they are tagged, and stay in the roster regardless of the filter.

**Discovery** scans the immediate subfolders of the workspace root (tagged repos only) and of the extra root for git repos not yet in the roster. For each it asks for the git URL, a tab color and a description, adds the project and writes its color scheme. `S` skips the rest, `N` never asks again (`DiscoveryIgnore`), `Esc` skips this one.

The owner, topic, workspace root, Temp folder and Release folder come from `%LOCALAPPDATA%\MindAttic\Setup\setup.json` (`{GitHubOwner, Topic, Workspace, TempFolder, ReleaseFolder}`); the environment variables `MINDATTIC_WORKSPACE`, `MINDATTIC_TEMP` and `MINDATTIC_RELEASE` win over the file. The defaults are `mindattic`, `wip`, the folder above the Launcher repo (else `D:\Projects\MindAttic`), `R:\` and `<Temp folder>\Apps`.

### Repos not on this machine yet

A tagged repo of the setup owner with no folder (or an empty one) is listed as "not on this machine yet". Opening it clones it through `MindAttic.Agency\clone-repo.ps1` (never a bare `git clone`), shows the script's output, adds it to the roster and goes on. A failed clone, or one still running after the clone time limit (default 30 minutes), starts nothing.

## Releases and publishing

The Launcher starts the engines that own these pipelines, each in its own tab (`Services/ShipTargets.cs`):

| Where | Runs |
|---|---|
| A project → Release (or dry run) | `MindAttic.Agency\shared\release-app.ps1 -Repo <name> [-DryRun]`, which builds into `<Release folder>\<repo>`. Offered by the repo's kind in `docs\workspace-repos.json` (unlisted repos need a `run.ps1`). |
| A project → Publish `<slug>` | MindAttic.Deploy for each entry in its `projects.json` whose `sourceDir` is in this repo, after asking Dry run or Publish. |
| A project → Publish mod | A repo with `nexus.json` or `thunderstore.toml`: an agent started with the prompt `/publish`. |
| Release & Publish | `release-app.ps1 -All`, `MindAttic.Deploy all`, or one Deploy entry. |

## Settings and persistence

One `AppSettings` object, stored through MindAttic.Vault at `%APPDATA%\MindAttic\MindAttic.Launcher\settings.json` and edited in MindAttic.Vault.Desktop. If the file doesn't exist, it is seeded once from a legacy `settings.json` at the repo root (or the workspace root).

| Field | Notes |
|---|---|
| `WindowsTerminalSettingsPath` | WT `settings.json` to splice color schemes into. |
| `AgentProviders` | Empty means the built-in four. A provider's model is the `--model` in its `RunCommand`. |
| `Projects` | The roster. Each has `Name`, `Repo`, `RepoUrl`, `Path`, `Description`, `OpenWith`, `RunCommand`, `TabAlias`, `TabColor`, `ColorScheme`, `Databases` (leftover), `SqliteDatabases`. |
| `DiscoveryIgnore` | Folders discovery won't offer. |
| `EngineTimeoutSeconds` | How long to wait for the daemon (default 10). |
| `CloneRepoTimeoutMinutes` | Clone time limit (default 30). |
| `BackupAzureSqlWakeTimeoutSeconds` | Leftover. |

Keys the Launcher doesn't model survive a save ([M.LNCH-LAW-2](BIBLE.md#M.LNCH-LAW-2)); retired keys are dropped on load. A `settings.json` that doesn't parse currently loads as defaults, and the next change saves those over it (M.LNCH-T277).

The GitHub token is in Vault's Tokens credentials and API keys are Vault's shared keys. The Launcher hands no credential to a CLI; the daemon does that when it starts one.

## Agent providers

| Key | Name | Default RunCommand |
|---|---|---|
| `Claude` | Claude Code | `claude --dangerously-skip-permissions --model claude-sonnet-5-5` |
| `Codex` | OpenAI Codex | `codex --dangerously-bypass-approvals-and-sandbox` |
| `Gemini` | Google Antigravity | `agy --dangerously-skip-permissions` |
| `Kimi` | Kimi Code | `kimi --yolo` |

Driving a session from a phone is Claude Code's own `/remote-control`.

## Windows Terminal color schemes

A project has a tab color and a matching `MindAttic-<Name>` scheme in Windows Terminal's `settings.json`: shared ANSI colors, with `background` derived from the tab color. `Services/WindowsTerminalSchemes.cs` splices it into the `schemes` array without reformatting the file, and leaves an existing name alone ([M.LNCH-LAW-4](BIBLE.md#M.LNCH-LAW-4)).

## Azure leftovers

Azure was decommissioned on 2026-11-26 (MAT-T297), and these parts of the code that used it are still there on 2026-12-25. They don't work: `kickstart.ps1`, which they call, no longer exists.

- The **Azure** menu and `azure kickstart` (M.LNCH-T216, M.LNCH-T232).
- The Azure SQL export: `azure export`, the database step of the backup (a skip when no project lists `Databases`, which is all `backup` uses), the database list in the Backup menu, the listing of old exports by `restore`, and the Azure CLI in `bootstrap` (M.LNCH-T275, M.LNCH-T232).

## Limitations

- Windows only (`net10.0-windows`, `win-x64`).
- Starting an agent CLI needs the Orchestrator daemon.
- No build, upload or deploy pipeline of its own.
- The extra root is fixed in code.

## Building and testing

```powershell
dotnet build   # TreatWarningsAsErrors=true, Nullable=enable
dotnet test    # NUnit 4
```

After editing anything under `docs/`, run `powershell -File tools/codex.ps1 doctor`; `codex.ps1 digest` regenerates `docs/BIBLE.digest.md`.

## Whole-number versioning

The csproj's `<Version>` ([HOUSE-LAW-1](../../MindAttic.HouseRules.md#HOUSE-LAW-1)) is major-only, and the menu header shows it as `vN`. It goes up by one on **every commit**, amends included: `.githooks/pre-commit` runs `pre-commit-bump-version.ps1`, which rewrites the version and stages it. `setup.ps1` sets `git config core.hookspath .githooks`; an older checkout needs that once by hand. If the version stops moving, check that setting and that `powershell.exe` is on `PATH`.

## Project layout

```text
MindAttic.Launcher/          the exe project
  Commands/                  Spectre.Console.Cli commands
  Menus/                     interactive screens
  Services/                  logic and the external-process/filesystem seams
  Models/                    Project, AgentProvider, AppSettings
  Ui/                        the keyboard-driven menu widget and chrome
  Interop/                   CommandLineParser, ConsoleBuffer
MindAttic.Launcher.Tests/    NUnit 4 tests
docs/                        overview, BIBLE (+ generated digest), SPEC, RELEASE, USER_STORIES, AMENDMENTS, rfc/
run.ps1, run.bat             run menu
setup.ps1, setup.bat         first-time checkout setup
tools/codex.ps1              docs doctor and digest
```

## Documentation

- [docs/BIBLE.md](BIBLE.md): architecture, laws, verified state, glossary.
- [docs/AMENDMENTS.md](AMENDMENTS.md): decisions not yet folded into the bible.
- [docs/USER_STORIES.md](USER_STORIES.md): per-capability status, generated from tickets.
- [AGENTS.md](../AGENTS.md) and [CLAUDE.md](../CLAUDE.md): agent instructions.

## License

This repository has no license file; all rights reserved.

---

Part of [MindAttic](https://mindattic.com) — see more projects at [github.com/mindattic](https://github.com/mindattic). Related: [MindAttic.Vault](https://github.com/mindattic/MindAttic.Vault) and [MindAttic.Deploy](https://github.com/mindattic/MindAttic.Deploy).
