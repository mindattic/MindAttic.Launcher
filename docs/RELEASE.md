---
layer: release
status: living
---
# MindAttic.Launcher — Release charter

> The one finish line this repo is working toward. Every open ticket in this repo sits under one of the epics
> below, and every epic is part of the milestone. Work that does not fit is out of scope until this milestone is
> reached (owner, 2026-11-27, MAT-T319).

## 1. What this is
The workspace launcher: a Spectre.Console menu and `host`/`commit`/`backup`/`restore`/`bootstrap` commands that
open per-project agent CLIs (hosted by the Orchestrator), commit and sync repos (roster = GitHub repos tagged
`wip`), and back the workspace up nightly.

## 2. The milestone: MindAttic.Launcher on R:, local-only {#milestone}
- **Milestone:** MS-76, "Launcher runs from R: with a local-only backup and correct agent credentials"
- **Published means:** internal tool, installed at `R:\MindAttic\Apps\MindAttic.Launcher\{Debug,Release}` by
  `run.ps1`; the Orchestrator and the Launcher.NightlyBackup job start the Release copy.
- **The natural stopping point:** the R: cutover is finished (no C: copy left), the nightly backup no longer
  depends on Azure (decommissioned 2026-11-26), every agent CLI gets the right credentials when launched or moved
  between logins, and the menus and docs say what is true. The launcher is then complete for the current
  workspace; new menus wait for a new charter.

## 3. Done when (acceptance checks)
1. build — `MindAttic.Launcher.slnx` builds clean on main.
2. exists — `R:\MindAttic\Apps\MindAttic.Launcher\Release\MindAttic.Launcher.exe`, and `C:\Apps\MindAttic.Launcher`
   does not exist.
3. harness — `MindAttic.Launcher.exe backup` completes with no Azure step and no error.
4. signoff — the owner opens a project tab for Claude and for Codex from the Launcher and both start signed in.

## 4. Epics, in priority order
| Priority | Epic (ticket) | What it delivers | Features |
|---|---|---|---|
| 900 | M.LNCH-T151 Runs from R: | Verified R: builds; C: copies removed; docs and comments describe the R: layout | M.LNCH-T152 R: deploy verified (990), M.LNCH-T153 No C: deploys remain (980), M.LNCH-T161 Docs describe the R: layout (970), M.LNCH-T162 Code comments name current exes (960) |
| 800 | M.LNCH-T154 Local-only backup | Backup with no Azure step; truthful backup menu; no Azure menu | M.LNCH-T155 Backups stay local (890), M.LNCH-T156 Backup menu names the Scheduler (880), M.LNCH-T215 No Azure menu (870) |
| 700 | M.LNCH-T157 Agent credentials | Each provider CLI gets its key/login from Vault, also after a login move | M.LNCH-T158 Provider API keys (790, requires M.VALT-T213), M.LNCH-T159 Login moves carry the token (780) |

The former E11 "Docs current" (M.LNCH-T160) was a bucket; its features moved into E8 above (MAT-T462).

The whole product, including what is already built and the milestone after this one (MS-132, "Launcher 1.1: every
flow verified", epic M.LNCH-T217 at 500), is in [`SPEC.md`](SPEC.md).

## 5. Out of scope (not before this milestone)
- Menu and exit-code test coverage (RFC 0001): MS-132, the next and final milestone.

Permanent exclusions (Create Repo, any Azure menu or path, Bob leftovers, cleanup sweeps, Orchestrator-owned tab
lifecycle) are on the spec's **Never in the product** list.

## 6. Current verified state
- Run menu over deploy-lib.ps1; Release (self-contained single-file) and Debug exes on R: (a9cde66, M.LNCH-T145);
  `-WaitPid` runs from a per-build Run copy (dec96bc, M.LNCH-T149).
- Launcher.NightlyBackup job runs the R: Release copy (e1aef03, M.SCHD-T75).
- The Orchestrator is found as `MindAttic.Orchestrator.Desktop.exe` with the old name as fallback
  (MainMenuCommand.cs).
- Nightly backup skips a missing/unreachable local SQL Server cleanly (d075b23, M.LNCH-T133).

## 7. Decision record
- 2026-11-27 — charter drafted from README/BIBLE/code/tickets; Legion vote: Approve, 8 of 9 voters answered (1 provider had no API key), all 8 Approve, plurality quorum reached; no dissent.
- Triage: 15 open → done 2 (T80, T138), duplicate 0, wont-do 8 (T23, T101, T120, T123, T124, T136, T137, T143), kept 5 (T70, T75, T96, T146, T150), new tasks 3 (M.LNCH-T163 remove Azure blob upload, M.LNCH-T164 README/BIBLE refresh, M.LNCH-T165 stale exe comments).
- 2026-11-30 — MAT-T360 consolidation (MAT-T381): 20 open → done 0, superseded 0, wont-do 0, kept 20 (T75, T161 and
  T164 reworded to target docs/overview.md); new MS-76 task M.LNCH-T216 removes the Azure menu; spec: built 41,
  active 9 tasks, next milestones 8 stories (MS-132).
