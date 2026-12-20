---
codex: 1
project: MindAttic.Launcher
code: M.LNCH
layer: stories
status: living
updated: 2026-10-14
---
<!-- GENERATED from MindAttic.Tickets/data/Tickets.db by `tickets db render`. Do not edit: this file is rewritten from the database; change stories and tickets with the tickets CLI. -->

# MindAttic.Launcher — User Stories
> ✅ done (shipped & tested) · 🟡 partial · ⬜ planned. Every ✅ cites the test.
> Personas: **Dev** (the developer running the workspace).

## Epic A — Launch agents in tabs
- **M.LNCH-US-A1 ✅** As a Dev, I can run `mindattic host --name <Project> [--provider <Key>]` to root
  an agent in the right repo; without `--provider` it resolves to the first-listed provider (Claude),
  so I get a working session in one step even from a script. *Given a roster with the project; When I
  host it with no explicit provider; Then the project's path and the first-listed provider are
  resolved.* *(verified by `Defaults_are_returned_when_AgentProviders_is_empty`,
  `Current_is_the_first_configured_provider`.)*
- **M.LNCH-US-A2 🟡** As a Dev, when I reference a provider that doesn't exist, the operation fails
  loudly rather than launching a default, so a typo never starts the wrong agent. *Given an unknown
  provider key; When resolving it; Then the caller gets nothing back to fall through to a loud
  error.* *(registry rejection verified by `SetModel_unknown_key_throws`; the `HostAgentCommand`
  `--provider` exit-code path itself — [M.LNCH-LAW-1](BIBLE.md#M.LNCH-LAW-1) — is not yet covered by an
  automated test.)*
- **M.LNCH-US-A3 🟡** As a Dev, opening a project tab asks fresh which agent CLI to launch it with —
  Claude first, then Codex, Gemini, Kimi — every single time, so nothing about "which CLI for this
  project" is ever saved and I can open the same project with a different CLI on a whim. *Given the
  Open Project Tab menu; When I pick a project; Then a picker over all configured providers appears,
  ordered Claude/Codex/Gemini/Kimi, and the launch uses whichever one I pick without persisting it.*
  *(the ordering contract is verified by `Defaults_order_is_Claude_Codex_Gemini_Kimi`; the menu-level
  picker itself — `OpenProjectMenu.PickProvider` — is exercised only interactively, no UI test
  harness exists yet.)*
- **M.LNCH-US-A4 ✅** As a Dev, a provider `RunCommand` with quoted/spaced arguments is split into argv
  correctly before exec. *Given a quoted command line; When split; Then quotes and escaped quotes
  are preserved.* *(verified by `Preserves_quoted_arg_with_spaces`,
  `Preserves_escaped_quote_inside_quoted_arg`, `Splits_unquoted_args`,
  `Empty_input_returns_empty_array`.)*
- **M.LNCH-US-A5 🟡** As a Dev, I can open a project tab from the interactive menu (title + color +
  scheme via `wt`) after picking the agent CLI for this launch. *WT command-line composition is
  covered, but the menu-driven open flow itself is exercised only interactively.* *(launcher partly
  verified by `WindowsTerminalLauncherTests`; menu path unverified.)*
- **M.LNCH-US-A6 ✅** As a Dev, I can set the model each agent CLI runs with — or revert to the CLI's
  own default — from the Settings screen, so I can switch Claude/Codex models without retyping the
  whole `RunCommand`. *Given a provider's RunCommand; When I set a model; Then the `--model` token is
  rewritten in place (or appended/removed) and persisted, leaving the static Defaults untouched.*
  *(token rewrite verified by `Set_rewrites_existing_flag_in_place`,
  `Set_appends_flag_when_absent`, `Set_blank_removes_flag_without_leaving_double_space`,
  `Set_then_Get_round_trips`; persistence by `SetModel_appends_flag_and_persists`,
  `SetModel_blank_clears_the_flag`, `SetModel_unknown_key_throws`,
  `SetModel_materializes_defaults_when_none_configured`.)*

## Epic B — Tab title & remote control
- **M.LNCH-US-B1 ✅** As a Dev, each host tab shows whether the agent is busy, so I can read the tab
  strip at a glance. *Given a Claude/Codex working footer **or a background shell the agent spawned
  still running**; When the pinner peeks the buffer; Then it reports busy and uses the play glyph.*
  *(verified by `LooksBusy_matches_the_Claude_working_footer`,
  `LooksBusy_matches_the_Codex_working_footer`, `LooksBusy_is_false_for_an_idle_prompt`,
  `HasBackgroundShell_matches_a_running_background_shell`,
  `HasBackgroundShell_is_false_for_an_idle_prompt_with_no_shells`,
  `Compose_uses_the_play_glyph_when_busy`.)*
- **M.LNCH-US-B2 ✅** As a Dev, I can broadcast text (e.g. `/remote-control`) to every running host tab
  for a provider via per-tab named pipes. *Given several host pipes; When I broadcast; Then only
  matching-provider pipes receive the payload.* *(verified by
  `Filters_pipes_by_provider_prefix_and_writes_payload`,
  `Reports_zero_delivered_when_no_pipes_match`.)*

## Epic C — Commit & push
- **M.LNCH-US-C1 ✅** As a Dev, I can commit + push one or all projects, with an auto-generated message
  from `git status --porcelain` when I give none. *Given a dirty tree; When I read status; Then it
  parses adds/mods/deletes/renames/untracked and composes a capped summary.* *(verified by
  `Status_codes_classified_correctly`, `Rename_picks_up_destination_filename`,
  `Untracked_files_count_as_added`, `Empty_porcelain_is_clean`, `Quoted_paths_are_unwrapped`,
  `AutoMessage_groups_by_action`, `AutoMessage_truncates_to_summary_when_over_limit`,
  `Short_format_uses_compact_counts`.)*
- **M.LNCH-US-C2 ✅** As a Dev, an unreadable repo (missing path / not a repo / timeout) is treated as
  "unknown", never silently "clean", so I never push past a broken status. *Given an error status;
  When summarized; Then it is not clean and surfaces the error.* *(verified by
  `Status_with_error_is_not_clean_and_short_returns_error`,
  `Status_for_missing_directory_returns_error_state`.)*

## Epic D — Backup
- **M.LNCH-US-D1 ✅** As a Dev, backup writes to a dated folder that never collides, walking
  `<date>`, `<date>_a`, …`_z`. *Given today's folder taken; When resolving; Then it appends the next
  free letter and throws only when all 27 slots are used.* *(verified by
  `ResolveTargetFolder_uses_dated_folder_when_unused`,
  `ResolveTargetFolder_appends_underscore_a_on_collision`,
  `ResolveTargetFolder_walks_to_first_available_letter`,
  `ResolveTargetFolder_throws_when_all_27_slots_taken`.)*
- **M.LNCH-US-D2 ✅** As a Dev, backup is reported failed if it was cancelled even when the tool's exit
  code looked successful. *Given a success code but cancelled=true; When computing OK; Then it
  reports failure.* *(verified by `ComputeOk_reports_failure_when_cancelled_even_on_a_success_code`.)*
- **M.LNCH-US-D3 ✅** As a Dev, each project database gets a real full backup, namespaced by server so
  the same DB on two instances doesn't collide, with illegal path chars scrubbed and identifiers
  escaped. *(verified by `ResolveBackupFilePath_places_bak_under_databases_subfolder`,
  `ResolveBackupFilePath_namespaces_by_server_so_same_db_on_two_instances_does_not_collide`,
  `ResolveBackupFilePath_scrubs_path_illegal_characters_in_server_and_database`,
  `BuildBackupSql_is_a_full_copy_only_checksummed_backup_with_escaped_identifiers` + the wider
  `SqlBackupServiceTests`.)*
- **M.LNCH-US-D4 ✅** As a Dev, the robocopy exclude lists match the original PowerShell launcher so the
  snapshot omits the same noise (bin/obj/etc.). *(verified by `Exclude_lists_match_original_PS_launcher`.)*
- **M.LNCH-US-D5 ✅** As a Dev, each project's SQLite databases get a real `.dump` backup (schema + data as
  portable SQL text), namespaced by project so a same-named db file doesn't collide, and sqlite3 is
  never invoked against a path that doesn't actually exist. *(verified by
  `ResolveBackupFilePath_places_sql_under_databases_sqlite_subfolder`,
  `ResolveBackupFilePath_namespaces_by_project_so_same_named_db_does_not_collide`,
  `BackupOne_fails_without_invoking_sqlite3_when_the_database_file_is_missing` + the wider
  `SqliteBackupServiceTests`.)*
- **M.LNCH-US-D6 ✅** As a Dev, `%APPDATA%\MindAttic` (Vault settings and credentials) is zipped into
  the same dated folder as the file/SQL/SQLite backups, degrading to a reported no-op rather than
  a failure when nothing has ever seeded Vault settings on this machine. *(verified by
  `Zip_reports_ok_without_writing_a_file_when_the_source_folder_is_missing`,
  `Zip_creates_a_real_zip_from_the_source_directory`, `ResolveZipPath_places_AppData_zip_directly_under_the_target_folder`.)*
- **M.LNCH-US-D7 ✅** As a Dev, `backup --keep <N>` prunes dated folders beyond the newest N, pruning a
  date's `_a`..`_z` collision siblings together with it rather than individually. *(verified by
  `ResolveStaleFolders_keeps_newest_N_dates`,
  `ResolveStaleFolders_prunes_collision_siblings_together_with_their_date`,
  `ResolveStaleFolders_prunes_nothing_when_under_the_limit`,
  `ResolveStaleFolders_treats_keep_zero_or_negative_as_keep_nothing`.)*
- **M.LNCH-US-D8 ✅** As a Dev, `restore --from <folder>` restores AppData, every SQL Server `.bak` and
  every SQLite dump found there — including the "database already exists" case, which is dropped to
  `SINGLE_USER` and force-replaced rather than left as a conflict. *(verified by
  `BuildRestoreSql_moves_a_single_data_and_log_file_to_the_mdf_ldf_names`,
  `BuildRestoreSql_numbers_a_second_data_and_log_file_as_ndf_and_suffixed_ldf`,
  `RestoreOne_moves_existing_database_to_single_user_before_restoring`,
  `RestoreOne_skips_single_user_when_the_database_does_not_exist`,
  `RestoreOne_reports_failure_without_throwing_when_restore_exits_nonzero` + the wider
  `SqlRestoreServiceTests`/`SqliteRestoreServiceTests`/`AppDataBackupServiceTests` (`Restore_*`).)*
- **M.LNCH-US-D9 ✅** As a Dev, the nightly backup Scheduled Task's status (registered, enabled, last
  run, next run) is visible and toggleable from inside Launcher instead of only in Task Scheduler's
  own UI, and every task this app creates lives under `\MindAttic\Launcher\`, per
  `MindAttic.HouseRules.md#HOUSE-LAW-11`. *(verified by
  `ParseQueryCsv_reads_enabled_state_last_run_and_next_run`,
  `ParseQueryCsv_reports_disabled_when_status_is_Disabled`,
  `BuildQueryArguments_targets_the_folder_qualified_task_name`.)*
- **M.LNCH-US-D10 ✅** As a Dev, `bootstrap` installs `sqlcmd` and SQL Server LocalDB via winget, trying
  each fallback id in order, without reinstalling something already on PATH. *(verified by
  `EnsureHard_skips_install_when_the_command_already_exists`,
  `EnsureHard_installs_via_the_first_winget_id_that_succeeds`,
  `EnsureHard_falls_through_to_the_next_winget_id_when_the_first_fails`.)*
- **M.LNCH-US-D11 ✅** As a Dev, `bootstrap` clones every `wip`-tagged repo not already present under
  the workspace root, reusing the same GitHub-topic discovery the roster filter already uses rather
  than a hand-maintained repo list. *(verified by
  `CloneAll_skips_a_repo_already_present_without_invoking_git`,
  `DeriveRepoName_takes_the_leaf_after_the_last_slash`, `DeriveCloneUrl_builds_an_https_github_url`.)*

## Epic E — Roster & discovery
- **M.LNCH-US-E1 ✅** As a Dev, new git repos under the workspace root are surfaced for adding, while
  registered or ignored ones are excluded. *(verified by
  `FindUnregistered_returns_only_unknown_git_repos_sorted`,
  `FindUnregistered_matches_registered_paths_with_trailing_separator`,
  `FindUnregistered_returns_empty_when_root_missing`, `FindUnregistered_tolerates_null_collections`.)*
- **M.LNCH-US-E2 ✅** As a Dev, a tab title strips the shared `MindAttic.` prefix (case-insensitively),
  preferring an explicit alias, so the tab strip stays readable. *(verified by
  `TabTitle_strips_the_shared_MindAttic_prefix`, `TabTitle_prefers_an_explicit_alias_over_the_name`,
  `TabTitle_leaves_names_without_the_prefix_untouched`, `TabTitle_strips_the_prefix_case_insensitively`.)*
- **M.LNCH-US-E3 ✅** As a Dev, adding a discovered project picks a tab color and writes a matching WT
  scheme idempotently (no duplicate or clobbered schemes). *(verified by
  `Insert_adds_scheme_preserving_existing_and_staying_valid_json`,
  `Insert_is_idempotent_when_scheme_already_present`, `Insert_handles_an_empty_schemes_array`,
  `Insert_ignores_a_same_named_profile_outside_the_schemes_array`,
  `Insert_returns_false_when_no_schemes_array` + `ColorPaletteTests`.)*
- **M.LNCH-US-E4 ✅** As a Dev, the roster shows only repos I've tagged `work-in-progress` on GitHub,
  degrading to the full roster (with a notice) when no token is set or the fetch fails, so tagging on
  GitHub is my one lever for what appears. *(verified by
  `FetchAsync_returns_lowercased_full_names_of_repos_carrying_the_topic`,
  `FetchAsync_paginates_until_a_short_page`, `FetchAsync_throws_on_a_non_success_response`,
  `Sorted_with_null_tagged_set_is_unfiltered`, `Sorted_keeps_only_projects_whose_repo_is_tagged`,
  `Sorted_excludes_a_project_with_no_parseable_github_remote_once_a_filter_is_active`.)*
- **M.LNCH-US-E5 ✅** As a Dev, an archived repo never appears in the roster even if it still carries the
  topic, and the launcher strips that stale tag on GitHub, or tells me once that my token can't,
  without repeating a refused request. *(verified by
  `FetchAsync_excludes_archived_repos_even_if_still_tagged`,
  `FetchAsync_strips_the_stale_topic_from_an_archived_repo_on_github`,
  `FetchAsync_does_not_strip_the_topic_from_an_archived_repo_that_lacks_it`,
  `FetchAsync_stops_stripping_after_github_refuses_and_flags_it`.)*

- **M.LNCH-US-E6 🟡** As a Dev, a Workflow menu item shows open tickets across the workspace, each
  repo's local-only work and GitHub state, and the ticket-log checks, through the MindAttic.Workflow
  library. The library calls are tested there; the menu itself has no test yet.

## Epic F — Settings persistence
- **M.LNCH-US-F1 ✅** As a Dev, my settings round-trip through Vault and unknown top-level / per-project
  keys are preserved across a Save. *(verified by `Save_persists_settings_round_trip`,
  `Save_preserves_unknown_top_level_and_per_project_keys`,
  `Load_returns_defaults_when_vault_is_empty`.)*
- **M.LNCH-US-F2 ✅** As a Dev, on first run with an empty Vault, my legacy `settings.json` seeds Vault
  once. *(verified by `Load_seeds_from_legacy_file_when_vault_is_empty`.)*

## Epic G — Freshness
- **M.LNCH-US-G2 ✅** As a Dev, the menu warns me when the running binary is older than the latest
  commit so I know to republish, flooring a same-day lag to zero and comparing across time-zone
  offsets. *(verified by `Evaluate_reports_whole_days_behind`,
  `Evaluate_returns_null_when_build_is_newer_than_head`, `Evaluate_returns_null_when_build_equals_head`,
  `Evaluate_floors_a_same_day_lag_to_zero_days`, `Evaluate_compares_across_time_zone_offsets`.)*

## Priority backlog
Dependency-ordered toward the headline goal (a frictionless single-binary workspace orchestrator):
1. **M.LNCH-US-A5** (🟡→✅) — make the menu-driven "Open Project Tab" flow testable (extract a pure tab
   spec from `OpenProjectMenu`) and verify it, closing the largest untested surface.
2. ⬜ Integration smoke test for the interactive menus (Backup / Commit / Settings)
   that today are exercised only by hand.
3. ⬜ End-to-end `mindattic commit` exit-code assertions over a temp git repo.

## Tickets
> Permanent log of every change and fix — this repo's ticket system. Rows are append-only: never
> delete or reword one; only move its Status (open → closed / wont-do) and fill in Ref. Status is
> a word, not a glyph, so tickets don't count toward the story index. Keep this section last.

| ID | Date | Type | Status | Summary | Ref |
|---|---|---|---|---|---|
| M.LNCH-T1 | 2026-10-12 | docs | closed | Start the permanent ticket log in USER_STORIES.md | — |
| M.LNCH-T2 | 2026-10-12 | fix | closed | Archived repos still tagged work-in-progress: strip the stale topic on GitHub, and tell the user once (instead of retrying silently) when the token can't edit topics | M.LNCH-US-E5, `FetchAsync_stops_stripping_after_github_refuses_and_flags_it` |
| M.LNCH-T3 | 2026-10-12 | docs | closed | Document the work-in-progress roster topic filter in README and as stories | M.LNCH-US-E4, M.LNCH-US-E5 |
| M.LNCH-T4 | 2026-10-12 | chore | closed | Add the /bughunt command; ASCII arrow in publish.ps1 output so the console doesn't garble it | — |
| M.LNCH-T5 | 2026-10-12 | feature | closed | Workflow menu item: open tickets, repo status and ticket-log checks via the MindAttic.Workflow library | M.LNCH-US-E6 |
| M.LNCH-T6 | 2026-10-13 | feature | closed | Add 'General Prompt' to Open Project Tab: opens a CLI rooted at the workspace root with every project in context | OpenProjectMenu.OpenGeneralPrompt |
| M.LNCH-T7 | 2026-10-13 | feature | closed | Menu redrawn as a Spectre live region (no flicker): clock, scrollbar, ellipsis cut-offs, spacer before < Back, Open Project Tab first | Ui/Menu.cs; M.FLOW-T9 spikes |
| M.LNCH-T8 | 2026-10-13 | chore | closed | Deploy to C:\Apps\MindAttic.Launcher like other apps: one deploy.ps1 (publish/launch/restart), generated deploy.bat + repo.path beside the exe; scripts/ removed | ExePathTests |
| M.LNCH-T9 | 2026-10-13 | feature | closed | Agent tabs git pull --ff-only before launch (Pull menu removed); Exit->Quit with spacer; Status item removed; menu redraws on resize; UTF-8 writer fix; token line hidden | GitServicePullTests |
| M.LNCH-T10 | 2026-10-13 | fix | closed | Token usage line drops zero-token models like <synthetic> and pads counts to one width (line is currently hidden) | ClaudeStatusService |
| M.LNCH-T11 | 2026-10-14 | chore | closed | NUnit tests for ClaudeStatusService (Services/ClaudeStatusService.cs): JSONL usage parsing dedupes by message.id, sums input/output/cache_creation/cache_read tokens per model, skips non-assistant lines, lines with no model and malformed JSON, only reads files written today; falls back to stats-cache.json last dailyModelTokens entry with labels today (cached) vs latest: date; rate-limit line color/icon thresholds at 75 and 90 percent and bar fill clamped to 20; FormatTokens boundaries (999, 1000, 9999, 10000, 1M) and ShortModelName mapping including claude- prefix stripping; needs a seam for the hard-coded ~/.claude dir so tests use a temp folder | 6535882 |
| M.LNCH-T12 | 2026-10-14 | chore | closed | NUnit tests for TopicRepoSync.FetchOrNull (Services/TopicRepoSync.cs): returns null without calling GitHub when the TokenStore has no or whitespace github token, returns the client's set when the fetch succeeds, degrades to null (full roster) on HttpRequestException, InvalidOperationException and TaskCanceledException, lets other exceptions propagate; use a temp TokenStore and a GitHubTopicRepos backed by a fake HttpMessageHandler as GitHubTopicReposTests does | df3fcf7 |
| M.LNCH-T13 | 2026-10-14 | chore | closed | NUnit tests for GitService process methods (Services/GitService.cs) against temp git repos with a local bare remote: Commit returns the status error for a non-repo, nothing to commit for a clean tree, uses the trimmed user message or AutoMessage otherwise, reports git push failed when the remote rejects, and synced on success; Pull fast-forwards and reports a no-upstream failure that IsNoUpstream recognizes; RemoteUrl returns origin or null; Clone reports cloned vs the git error text; FetchShortStatuses maps each project to its short status | 66a6cf1 |
| M.LNCH-T14 | 2026-10-14 | chore | closed | NUnit tests for HostAgentCommand (Commands/HostAgentCommand.cs) argument resolution: --path wins over --name, unknown --name returns 1, neither returns 64, unknown --provider returns 4 instead of falling back, empty RunCommand returns 2, title falls back from --title to --name to the folder name of --path (trailing separator trimmed), NO_COLOR is stripped and --prompt appended as the last arg; PullBeforeLaunch skips non-repos and stays quiet on no-upstream; extract the pure resolution/ProcessStartInfo building into testable helpers first | 72774ad |
| M.LNCH-T15 | 2026-10-14 | chore | closed | NUnit tests for the backup and restore CLI subcommands (Commands/BackupCommand.cs, Commands/RestoreCommand.cs): backup returns 1 when the target folder can't be resolved, exit code is 0 only when files, AppData, every SQL and every SQLite result succeed, --keep N prunes only the stale dated folders from ResolveStaleFolders and keeps going when a delete fails, FormatBytes unit boundaries; restore returns 2 for a missing or blank --from, skips AppData when AppData.zip is absent, finds .bak files recursively under Databases and restores into --server or the default instance, matches SQLite dumps to roster projects case-insensitively and skips unmatched ones; inject the services so tests don't hit robocopy/sqlcmd | BackupRestoreCommandTests / 607f026 |
| M.LNCH-T16 | 2026-10-14 | chore | closed | NUnit tests for BootstrapCommand (Commands/BootstrapCommand.cs): missing GitHub token or a null TopicRepoSync result marks the run failed without cloning, --skip-optional skips the optional-tool prompts, already-installed optional tools are skipped, any failed hard prerequisite or clone yields exit 1, FindNewestBackupFolder picks the lexically newest dated folder and returns null when the backup base is missing or unreachable, and an explicit --from is passed through to RestoreCommand; needs seams for PrerequisiteService, WorkspaceCloneService and the console prompts | 41f4f5f |
| M.LNCH-T17 | 2026-10-14 | chore | closed | NUnit tests for CommitCommand (Commands/CommitCommand.cs): an unknown --project throws instead of silently no-oping (M.LNCH-LAW-1), a project whose path is missing or whose status is invalid sets exit 1 but the loop continues to the rest, clean repos are reported as nothing to commit and don't fail the run, a failed commit/push returns 1, the default target set is ProjectRoster.Sorted filtered by the wip topic set while --project ignores the topic filter | 5c139ab |
| M.LNCH-T18 | 2026-10-14 | chore | closed | NUnit tests for the Ui/Menu.cs pure helpers (make Navigate, Resolve, Thumb, Truncate, Fit internal with InternalsVisibleTo): Up/K wraps from 0 to the last row, Down/J wraps to 0, Home/End, PageUp/PageDown clamp to the ends, other keys return false; Enter on the Back sentinel row yields Back, Escape yields Back only when allowBack, custom keys are ignored on the Back row; Thumb fills the track when everything fits and scales length/offset otherwise; Truncate handles max 0, 1 and exact length with an ellipsis; Fit drops markup and escapes when too wide | adadad7 |
| M.LNCH-T19 | 2026-10-14 | chore | closed | NUnit tests for HostInputPipeServer (Services/HostInputPipeServer.cs) directly via its test ctor: PipeName lowercases the provider key and appends the pid, empty payloads are not forwarded to the sink, multiple sequential client connections are each delivered, UTF-8 non-ASCII text survives, and Dispose returns promptly (under ~1s) even while waiting for a connection; today it is only exercised as a fixture inside RemoteControlBroadcasterTests | a642c75 |
| M.LNCH-T20 | 2026-10-14 | chore | closed | NUnit tests for the logic-bearing menu helpers (extract to internal static and test): SettingsMenu.Mask (8 chars or fewer fully masked, otherwise first4 and last4), WorkflowMenu.GitHubCell (git error, no GitHub remote, unknown index, not found, archived, wip vs untagged), DiscoverProjectsMenu.UsedColors (first project to claim a hex wins, case-insensitive, blank TabColor ignored), BackupMenu FormatBytes/Format and ScheduledBackupMenu.Describe boundaries | f5b827e |
| M.LNCH-T21 | 2026-10-14 | fix | closed | Nightly backup saves no SQL databases: Bob found its 13 by listing every user database on (localdb)\MSSQLLocalDB, but Launcher only backs up roster-listed databases (none are listed) against localhost, and Bob's task is already unregistered; add LocalDB auto-discovery (or default) before the 00:00 run, and commit the uncommitted backup/restore/bootstrap work | 89b2e8c / SqlBackupServiceTests.DiscoverDatabases_defaults_to_localdb_and_returns_one_target_per_line |
| M.LNCH-T22 | 2026-10-14 | fix | closed | Finish absorbing Bob into bootstrap: no LocalDB create/start, no --server (restore defaults to localhost), GitHub token needed before AppData is restored, clones only wip repos and never pulls existing ones, no AI CLI installs, no PATH refresh after winget, Claude desktop/Antigravity detected by the wrong command; comments name a bootstrap.ps1 that is setup.ps1 | 2ad8597 |
| M.LNCH-T23 | 2026-10-14 | chore | wont-do | Retire Bob cleanly: nothing prunes R:\Backup\Bob any more, MindAttic.HouseRules.md:73 still points at Bob's task script, workspace-repos.json and the agent command catalogs still list Bob files; Bob's superseded banner is uncommitted on an archived repo | portfolio reset: Bob archived; leftovers harmless |
| M.LNCH-T24 | 2026-10-15 | chore | closed | Remove duplicate command copies (/bughunt, /deploy, /quickload, /quicksave) now centralized at the user level (~/.claude/commands) | M.FLOW-T14 |
| M.LNCH-T25 | 2026-10-15 | fix | closed | Bump the Launcher to MindAttic.Workflow 2.0.0: on 1.0.0 its Workflow menu reads the old markdown, which is now a pointer, so it lists no tickets | 189 Launcher tests pass on MindAttic.Workflow 2.0.0; its Workflow menu now reads the database |
| M.LNCH-T26 | 2026-10-16 | feature | closed | Mass commit (menu and commit command) aligns every commit to a workflow ticket, creating a closed one when the message names none, and commits the workflow database last | WorkspaceCommitterTests |
| M.LNCH-T27 | 2026-10-16 | fix | closed | Workflow database sync commits cite a ticket the run created, and a database-only change gets its own ticket, so the workspace commit-msg hook accepts them | WorkspaceCommitterTests |
| M.LNCH-T28 | 2026-10-16 | chore | closed | install.ps1 adds this repo's 8 .prose/commands stubs for the shared global commands, so any LLM client finds them | mindattic-agent-standard/install.ps1 run 2026-10-16 |
| M.LNCH-T29 | 2026-10-16 | fix | closed | Mass commit never stages Prose's local agent state (.prose/agent-session.json*, agent-queue.json*, quicksave.md, archive/), which Prose's own .gitignore keeps out of every repo; .prose/commands stays tracked | WorkspaceCommitterTests.Prose_local_agent_state_is_never_committed_and_alone_reads_as_clean |
| M.LNCH-T30 | 2026-10-16 | fix | closed | Mass commit failed in repos that already .gitignore Prose's agent state (git add refuses an exclude pathspec naming an ignored path); stage with git add -A, then unstage the state with git reset | WorkspaceCommitterTests.A_repo_that_already_gitignores_prose_state_still_commits |
| M.LNCH-T31 | 2026-10-16 | fix | closed | Mass commit leaves a repo committed but unpushed when its remote moved ahead: on a rejected push, rebase onto the remote (autostash) and push again; a conflicting rebase is aborted and reported, leaving the local commit as it was | WorkspaceCommitterTests.A_remote_that_moved_ahead_is_rebased_onto_and_the_commit_still_pushes, A_conflicting_rebase_is_undone_and_the_local_commit_is_kept |
| M.LNCH-T32 | 2026-10-16 | fix | closed | Mass commit skips a clean repo that is still ahead of its upstream (an earlier push failed), so it stays unpushed forever; push those too, with the same rebase-on-rejection | WorkspaceCommitterTests.A_clean_repo_left_ahead_by_an_earlier_failed_push_is_pushed |
| M.LNCH-T33 | 2026-10-16 | chore | closed | Bug hunt: run an exhaustive /bughunt over the whole repo and fix every real bug found (each fix under its own fix ticket), then hunt again; close this only when a full pass finds nothing | c1e4286 |
| M.LNCH-T34 | 2026-10-16 | chore | closed | Run the full unit test suite and fix every failure (each under its own fix ticket) until it passes; put the passing run in --ref. No test project: close this wont-do saying so | full suite passed 359/359, 0 failed, 2026-10-22 (dotnet test MindAttic.Launcher.Tests, worktree at main) |
| M.LNCH-T35 | 2026-10-16 | chore | closed | Clean up code and docs: remove dead code, stale comments and outdated or duplicated docs, and simplify where behaviour doesn't change (/simplify); tests stay green | da298ac |
| M.LNCH-T36 | 2026-10-16 | docs | closed | Bring README.md up to date with the code as it is now (what it is, setup, usage, commands, current state), following codex-standard/README-STYLE.md; README.htm regenerated if the repo has one | b4bcd78 |
| M.LNCH-T37 | 2026-10-16 | fix | closed | A push GitHub refuses because the repo is archived (read-only) is reported as an expected 'archived on GitHub; kept local' notice, not a push failure, so an archived repo (MindAttic.Bob) stops failing every commit run and its exit code | WorkspaceCommitterTests.An_archived_remote_keeps_commits_local_without_failing_the_run |
| M.LNCH-T38 | 2026-10-18 | feature | closed | Follow the Orchestrator's billing mode (M.ORCH billing switch): ProviderCredentials pushes ANTHROPIC_API_KEY from the Vault only when the mode is API (today it pushes it whenever no claude.ai login exists at launch, so a later /login still bills the key), and a hosted Claude tab can be restarted in place on request over its pipe: end the claude process between turns and start claude --resume <session id> with the new mode's environment, so the conversation carries on billing the right account | 33c79cc |
| M.LNCH-T39 | 2026-10-18 | fix | closed | bootstrap installs the Claude Code, Codex and Antigravity CLIs but not the Kimi Code CLI (kimi) that the default Kimi provider runs, so a Kimi tab fails on a freshly bootstrapped machine; needs a confirmed unattended install source (uv tool / pip / winget) before adding it to PrerequisiteService.AiClis | ff1504c |
| M.LNCH-T40 | 2026-10-18 | feature | closed | Onboarding: setup.ps1 and a new adopt-repos command tag every GitHub repo the token can see as wip so the roster is full on first launch | — |
| M.LNCH-T41 | 2026-10-18 | feature | closed | A new Prompt.TextOrCancel UI helper lets Esc cancel the commit-message prompt in CommitMenu instead of being silently ignored | — |
| M.LNCH-T42 | 2026-10-18 | chore | closed | Stop registering MindAtticLauncherNightlyBackup (Services/ScheduledTaskService, Menus/ScheduledBackupMenu, tools/register-nightly-backup-task.ps1); the backup menu points at the WatchDog job (job now in MindAttic.WatchDog M.WD-T6) | 9148a9c |
| M.LNCH-T43 | 2026-10-19 | chore | wont-do | Convert tracked source files to LF line endings via .gitattributes, per HOUSE-LAW-13 (low priority) | — |
| M.LNCH-T44 | 2026-10-20 | feature | closed | Read the orchestrator's pace status from its database: MindAttic.Orchestrator now keeps it as the rl-status row of data/orchestrator.db's state table (M.ORCH-T526), found as OrchestratorDb.StatePath finds it (MINDATTIC_ORCHESTRATOR_DB, else <workspace>\MindAttic.Orchestrator\data\orchestrator.db, else %APPDATA%\MindAttic\MindAttic.Orchestrator\orchestrator.db); ClaudeStatusService should read that row (read-only, short busy timeout, newer timestamp of row and file wins) and fall back to ~/.claude/rl-status.json, which the orchestrator keeps exporting until every outside reader has switched | ClaudeStatusServiceTests (31ad24b) |
| M.LNCH-T45 | 2026-10-20 | docs | closed | Publish MindAttic.Launcher docs to GitHub Pages via the shared Toolkit DocFX pipeline: run adopt-docs-site.ps1 (README.md as home page, docs/*.md as articles, API reference only where the code builds in CI), enable Pages with build_type=workflow, set the repo homepage URL, retire tools/build-readme.ps1 and README.htm, confirm the docs Actions run is green and https://mindattic.github.io/MindAttic.Launcher/ returns 200. Depends on MAT-T8. | f493703 |
| M.LNCH-T46 | 2026-10-20 | chore | closed | Follow MindAttic.Workflow's rename to MindAttic.Tickets (M.FLOW-T120): MindAttic.Tickets package and namespaces, the tickets CLI, the Tickets menu, data/Tickets.db, docs and tests | 555c23b |
| M.LNCH-T47 | 2026-10-20 | feature | closed | Open Project Tab: collapse dot-named projects (MindAttic.*, GTFO.*) into per-prefix disclosure rows (▸); Esc pops one level before exiting | — |
| M.LNCH-T48 | 2026-10-20 | feature | closed | Per-CLI Claude login in the Launcher's own menu (follows M.ORCH-T559): when opening a Claude tab, offer the per-CLI logins signed in under %USERPROFILE%\.claude-accounts\<email> (orchestrator login --account <email>) beside the global login, and start the tab's claude with CLAUDE_CONFIG_DIR set to the chosen account's folder, as 'orchestrator start <repo> --account <email>' already does by wrapping the host in a PowerShell that sets it; without a choice the tab uses the global login exactly as today | 67c9897 |
| M.LNCH-T49 | 2026-10-21 | docs | closed | Update USER_STORIES.md | — |
| M.LNCH-T50 | 2026-10-22 | docs | closed | Update USER_STORIES.md | — |
| M.LNCH-T51 | 2026-10-22 | feature | wont-do | Launcher tabs pick a Claude login too: opening a project's Claude tab from the Launcher (menus and host) runs it under the login orchestrator accounts pick chooses (setting CLAUDE_CONFIG_DIR for the tab; no variable for the global login, and no change when the orchestrator isn't installed), and host takes --account <email> to name one, so tabs opened outside the dashboard also spread one CLI per Claude Team account | Superseded by M.LNCH-T53 |
| M.LNCH-T52 | 2026-10-22 | feature | closed | Move a running CLI to another login: the host pipe's restart-resume request takes an optional configDir (empty = the global login), and the host restarts that tab's CLI at its next idle point with claude --resume under that CLAUDE_CONFIG_DIR, so the same conversation carries on billing the other account | 256ab10 |
| M.LNCH-T53 | 2026-10-22 | feature | closed | Ask which account a Claude tab belongs to: when the Launcher opens a Claude tab (menus and host) and more than one Claude login is signed in (the global ~/.claude login plus each ~/.claude-accounts per-CLI login), it lists them by email with each one's 5h/week left and which already have a CLI, preselects orchestrator accounts pick's choice (Auto), and starts the tab's CLI under the chosen login's CLAUDE_CONFIG_DIR (none for the global login); host --account <email> skips the question, a single login skips it, and the tab title shows the account, so one computer runs several CLIs each logged in as a different person. Supersedes M.LNCH-T51 | 5ca3e9c |
| M.LNCH-T54 | 2026-10-22 | feature | closed | A Launcher scoped to one person: MindAttic.Launcher --account <email> runs the whole Launcher as that Claude login; every Claude tab it opens, from any repo, sets that login's CLAUDE_CONFIG_DIR explicitly in the tab's own command (Windows Terminal tabs don't inherit the Launcher's environment), so every CLI from it bills that person; its window and tab titles show the login's alias (read from mindattic-account.json in the login's folder, else the email); it never asks which account (that question is only for an unscoped Launcher, M.LNCH-T53); and an account that isn't signed in yet is signed in first (orchestrator login --account) before the Launcher opens | def9cdc |
| M.LNCH-T55 | 2026-10-22 | feature | closed | A terminal window per person in the Launcher: Claude tabs the Launcher opens (and a scoped Launcher, M.LNCH-T54) go into the Windows Terminal window named for the tab's login (wt -w <alias>) with the login's initials badge in the title and its tab color, the same rule as the Orchestrator (M.ORCH-T616), read from mindattic-account.json in the login's folder | d4ffb0a |
| M.LNCH-T56 | 2026-10-22 | feature | closed | Initials icons on terminal tabs: each Claude login gets its own Windows Terminal profile through a Terminal fragment (%LOCALAPPDATA%\Microsoft\Windows Terminal\Fragments\MindAttic) whose icon is a generated image of its initials (JR, AR, RD) on its tab color, and its tabs open with that profile (wt new-tab -p), so ownership shows as an icon as well as the [JR] title badge; regenerated when a login's alias or initials change | LoginTerminalProfilesTests; 5e9abea |
| M.LNCH-T57 | 2026-10-22 | fix | closed | A failed SQLite restore deleted the live database; move it aside and put it back on failure | RestoreOne_puts_the_existing_database_back_when_the_restore_fails |
| M.LNCH-T58 | 2026-10-22 | fix | closed | Restoring SQLite dumps put every dump of a project over its first database file; match dumps by file stem | RestoreCommand.RestoreSqliteDatabases |
| M.LNCH-T59 | 2026-10-22 | fix | closed | SQLite backups of same-stem databases in one project overwrote each other's dump | Backup_numbers_a_dump_whose_file_stem_collides_with_an_earlier_one |
| M.LNCH-T60 | 2026-10-22 | fix | closed | A failed AppData zip left a corrupt AppData.zip in the dated backup folder | AppDataBackupService.Zip |
| M.LNCH-T61 | 2026-10-22 | fix | closed | One malformed line in a Claude session log dropped the rest of that file's usage from the status line | ClaudeStatusService.ParseJsonlUsage |
| M.LNCH-T62 | 2026-10-22 | fix | closed | backup --keep N prunes older backup folders even when the new backup failed, so a run of failing backups deletes the good ones; prune only after the new backup succeeds | 7e51533 |
| M.LNCH-T63 | 2026-10-22 | chore | closed | Finish the bug hunt M.LNCH-T33 closed early: a full /bughunt pass over what it didn't re-read (Ui/, the Menus/ files beyond the restore/backup ones, the pipe and interop services, the shell scripts), fixing each real bug under its own fix ticket, then one more full pass; close only when a full pass finds nothing | da9b5f1 |
| M.LNCH-T64 | 2026-10-22 | feature | closed | host --resume <session>: let MindAttic.Launcher host start a Claude tab by resuming a given Claude session (claude --resume <id>) instead of a fresh one, so the Orchestrator's embedded panes (M.ORCH-T618) reopened after a dashboard restart run through the Launcher host again and keep its input pipe, control pipe, restart-resume and account moves, instead of running bare claude --resume | ClaudeResumeTests (39ce294) |
| M.LNCH-T65 | 2026-10-22 | feature | closed | Ask which account before opening the tab: when an unscoped Launcher opens a Claude tab and more than one login is signed in, ask which account in the Launcher itself (the same list as M.LNCH-T53's in-tab question, Auto preselected) before opening the tab, then open it in that person's window with their badge and color (M.LNCH-T55) and pass the choice to host as --config-dir, so the tab never asks again; a single signed-in login and a scoped Launcher skip the question as now | ClaudeTabLoginTests (67c9897) |
| M.LNCH-T66 | 2026-10-23 | fix | closed | Move the Launcher onto MindAttic.Tickets 3.0.0 (C:\LocalNuGet; M.TIX-T131) and redeploy it BEFORE the ticket database moves to SQL Server: WorkspaceCommitter adds and closes a ticket per commit through TicketsDb, and on 2.0.0 those writes would land in data/Tickets.db, which after tickets db server migrate is only the SQL Server copy (rewritten after every change), so they would be lost. Bump MindAttic.Launcher.csproj, build, run its tests, deploy.ps1; then tell the MindAttic.Orchestrator window so it runs the migration. Also remove the stale worktree D:\Projects\MindAttic.worktrees\MindAttic.Launcher\M.TIX-T131 (branch orch/m.tix-t131-launcher, unchanged) | 0ec10de |
| M.LNCH-T67 | 2026-10-23 | feature | closed | Take the orchestrator's emergency-failover restart (M.ORCH-T664, docs/ORCHESTRATION.md 'Emergency failover to the API key'): a control-pipe restart-resume with "reason":"failover" bills its 'billing' (api: ANTHROPIC_API_KEY set to the Vault's Claude key; team: removed) for that CLI alone, never dropped because billing.json's mode differs, kept for the CLI's later restarts until another request says otherwise, under its configDir; with "now":true restart at once (its turn already ended at a limit error) instead of waiting for the idle point | 7181832 |
| M.LNCH-T68 | 2026-10-23 | fix | closed | Setup menu: 'blank to clear' on Alias/Description/Color fields could never clear, since a blank Enter returned the prompt's default (the current value); blank now clears and Esc cancels | da9b5f1 |
| M.LNCH-T69 | 2026-10-23 | feature | closed | Tab titles colon badge (from M.ORCH-T632): LoginLook.Badge() 'JR: Repo [Claude]' instead of '[JR] Repo [Claude]'; Project.cs NamePrefix (and ColorPalette's) strips GTFO. and Unity. as well as MindAttic.; update LoginLookTests and any Project/WindowsTerminalLauncher tests asserting the bracket format. The Orchestrator side landed in e4c46e4. | 8069dc7 |
| M.LNCH-T70 | 2026-10-23 | fix | open | Restart-resume that moves a Claude tab to another login (control pipe configDir, account moves/failovers) must also set CLAUDE_CODE_OAUTH_TOKEN for the new folder from the Orchestrator's sealed Vault entry (%APPDATA%\MindAttic\ClaudeLogins\tokens.json, keyed by email: {sealed: DPAPI CurrentUser base64 with entropy 'MindAttic.Orchestrator.ClaudeLoginToken', minted, expires}) or remove it, and unset ANTHROPIC_AUTH_TOKEN; today the tab keeps the token it started with (M.ORCH-T696), and the token, not CLAUDE_CONFIG_DIR, picks the account, so a move doesn't take effect | M.ORCH-T696 |
| M.LNCH-T71 | 2026-10-23 | feature | closed | Resolve the Claude account once at Launcher startup (from current org members and their eligibility via orchestrator members --json, the SQL Server-backed store per M.ORCH-T658) instead of the stale local .claude-accounts folder enumeration, and drop the redundant per-tab Open it on which Claude account? screen (ClaudeAccountMenu/ClaudeTabLogin, M.LNCH-T65) now that --account-style scoping (M.LNCH-T54) covers the whole session; the host's own --config-dir-less fallback prompt (M.LNCH-T53) is unaffected | WhoIsUsing/OrchestratorMembers |
| M.LNCH-T72 | 2026-10-23 | feature | closed | Who's-using startup prompt offers API Key alongside real org members: picking it switches the dashboard's billing mode to the Vault key (orchestrator billing api) and runs the Launcher unscoped, so every CLI it opens bills the organization instead of a person's seat | — |
| M.LNCH-T73 | 2026-10-23 | docs | closed | Update USER_STORIES.md | — |
| M.LNCH-T74 | 2026-10-24 | fix | closed | MindAttic.Cryptography never shows in the Launcher roster (found by MAT-T26 sweep): its settings.json repoUrl and its local origin are still https://github.com/mindattic/Cryptography.git, the pre-rename name; GitHub now calls it mindattic/MindAttic.Cryptography (tagged wip), so ProjectRoster's wip filter (GitHubRepoRef.Parse vs TopicRepoSync's set) never matches. Fix: when a project's repoUrl isn't in the tagged set, resolve the repo's current full name via the GitHub API (a renamed repo redirects) and heal repoUrl in settings.json, like RepoUrlBackfill does for blank ones; also git remote set-url origin in D:\Projects\MindAttic\MindAttic.Cryptography so docs/workspace-repos.json regenerates with the new URL | 777cfd8 |
| M.LNCH-T75 | 2026-10-24 | fix | closed | Scheduled Backup menu still says the nightly backup lives in 'MindAttic.WatchDog' (Menus/ScheduledBackupMenu.cs lines 22 and 29; docs/overview.md): the project is MindAttic.Scheduler since M.SCHD-T17. Say MindAttic.Scheduler in the user-facing text and docs/overview.md | 234b9b1 |
| M.LNCH-T76 | 2026-10-24 | docs | closed | Update USER_STORIES.md | — |
| M.LNCH-T77 | 2026-10-25 | feature | closed | When this Launcher is running 'inside' the Orchestrator (hosted/embedded, as opposed to its own standalone window), opening a new CLI routes into the Orchestrator's embedded Terminals panel (requires MindAttic.Orchestrator's side of this, see the linked ticket) as a new tab beside the existing ones, instead of opening a separate Launcher-owned window. Needs a way for this process to detect 'inside the Orchestrator' mode (e.g. a flag/mode passed when the Orchestrator starts/hosts it, or a handshake over the existing pipe the Orchestrator's --show deep-link already uses). The existing spawn entry point is Commands/HostAgentCommand.cs -- extend it to route there when hosted, falling back to its current standalone-window behavior otherwise. | WindowsTerminalLauncherTests |
| M.LNCH-T78 | 2026-10-25 | feature | closed | Relocate reason on the control pipe (Dock/Undock): a restart-resume request with reason:relocate carries neither billing nor configDir and means end this CLI here once idle instead of restarting it, so the Orchestrator can reopen it resumed elsewhere; the watch loop's per-tick decision is extracted into HostAgentCommand.NextAction (Wait/Drop/Relaunch/Relocate) for unit testing without a real claude.exe process | 6267f12 |
| M.LNCH-T79 | 2026-10-25 | feature | closed | Generalize Project.ShortName to drop a dot-prefix only when two or more known projects share it, instead of a hardcoded GTFO./MindAttic./Unity. list; fix the scoped menu's own console title (hardcoded RD: + redundant alias suffix) to use the real initials and the generalized name | 2f5fec9 |
| M.LNCH-T80 | 2026-10-25 | chore | closed | Find and launch the Orchestrator as MindAttic.Orchestrator.Desktop.exe (OrchestratorCli.cs, MainMenuCommand.cs) after its exe rename (M.ORCH-T844) | already done: MainMenuCommand.cs:239 tries MindAttic.Orchestrator.Desktop.exe first |
| M.LNCH-T81 | 2026-10-25 | fix | closed | Start the Orchestrator dashboard by its new name MindAttic.Orchestrator.Desktop.exe (M.ORCH-T844 renamed it; the old MindAttic.Orchestrator.exe is only kept as a legacy fallback) | c3f30b7 |
| M.LNCH-T82 | 2026-10-26 | feature | closed | Open CLIs through an Orchestrator TermHost when no dashboard is listening, so they appear on the dashboard's next start instead of in a Windows Terminal window (M.ORCH-T922 phase 1) | 046fb61 |
| M.LNCH-T83 | 2026-10-26 | fix | closed | A Launcher started on its own (not embedded in the dashboard) still opens agent tabs in Windows Terminal while the dashboard is running: when TermHost is installed, start every CLI in a TermHost regardless of where the Launcher runs, so it always appears in the Orchestrator dashboard (via the session registry and term-session bus kind) and survives any window closing (follow-up of M.LNCH-T82) | 480c6d7 |
| M.LNCH-T84 | 2026-10-26 | fix | closed | Launcher-started CLIs carry no login: TermHostLauncher.Arguments (Services/TermHostLauncher.cs:49-56) passes no --login or --repo, so the TermHost registers Login=null and ConfigDir from the Launcher's own env; the dashboard puts the tab on the global login's page with the wrong colour until the CLI's first turn, and the gateway treats it as the default org (wrong watchers can see it, the right org can't); pass the login and repo to TermHost (found by bughunt pass 2) | e15a9bc |
| M.LNCH-T85 | 2026-10-26 | fix | closed | TermHostLauncher.InstallDir is hard-coded to C:\Apps\MindAttic.Orchestrator (Services/TermHostLauncher.cs:14) and ignores MINDATTIC_TERMHOST, while the Installer can install under %LOCALAPPDATA%\Programs, so on such machines the standalone Launcher silently falls back to Windows Terminal; resolve the install like TermHostInstalls (found by bughunt pass 2) | f39d02d |
| M.LNCH-T86 | 2026-10-26 | fix | closed | The Launcher's TermHost path doesn't apply the API-key person's pane setup that PaneRequest.ApiKeySetup does (TerminalPanes.cs:97-104): it neither sets MINDATTIC_CLAUDE_BILLING nor strips CLAUDE_CODE_OAUTH_TOKEN/ANTHROPIC_AUTH_TOKEN, so an inherited OAuth token can take precedence over the API key for CLIs on the API-key login; mirror ApiKeySetup (found by bughunt pass 2) | 5743715 |
| M.LNCH-T87 | 2026-10-26 | fix | closed | The Launcher's ClaudeRestartGate (Services/ClaudeRestartGate.cs:~38) requires state=='idle', so a CLI whose Stop hook was cut off after the Orchestrator's 'deciding' save (M.ORCH-T1036) is never restarted or resumed; treat a 'deciding' mark older than 75s as idle, matching the Orchestrator (found by bughunt pass 3) | 0c5856a |
| M.LNCH-T88 | 2026-10-26 | fix | wont-do | AccountScope.Ensure sends the API-key login (api-key@mindattic.vault) through the claude.ai OAuth sign-in flow instead of recognizing it's Vault-key-based | 1c51228 |
| M.LNCH-T89 | 2026-10-27 | chore | wont-do | Follow the Orchestrator dashboard exe rename (M.ORCH-T1205): MainMenuCommand starts MindAttic.Orchestrator.Desktop.Wpf.exe, falling back to the old name, and honours the Preferred dashboard setting | MAUI epic retired (M.ORCH-T1292): a second Maui shell only splits the stack into two apps to maintain; WPF stays the one desktop shell |
| M.LNCH-T90 | 2026-10-27 | chore | closed | Add 1 file(s); Update 13 file(s) | — |
| M.LNCH-T91 | 2026-10-27 | fix | closed | Roster lists RogueTrader.Overwatch and RogueTrader.Shared 6x each (duplicate settings.json entries, no dedup) | bb37d4b |
| M.LNCH-T92 | 2026-10-29 | fix | closed | CLI tabs opened for the root/non-project checkout show 'MindAttic' as the tab title; should show 'General' instead | c404a7b |
| M.LNCH-T93 | 2026-10-29 | chore | closed | Remove the 7 orphaned pre-rename Unity.* settings.json entries left after the Unity.Rea.* repo renames | settings.json manual edit, backup at settings.json.bak-M.LNCH-T93 |
| M.LNCH-T94 | 2026-10-31 | feature | closed | LAMP: move MindAttic.Launcher's app-level settings and keys to MindAttic.Vault.Desktop (manifest, LoadOrSeed, shared named keys, cog opens Vault) | c930166 LampSettingsTests (Launcher.Tests 640/640) |
| M.LNCH-T95 | 2026-10-31 | fix | closed | Launcher should set the Claude key that Orchestrator's Vault assignment approves on new CLIs, not the keyring's first key, so the two never disagree after LAMP | fdd77a8 ProviderCredentialsKeyTests (5/5); suite 646/646 |
| M.LNCH-T96 | 2026-10-31 | fix | closed | Codex CLIs never get OPENAI_API_KEY from Vault: ProviderCredentials looks up provider 'Codex', which no keyring entry or ProviderCatalog alias maps to openai (pre-existing, found under M.LNCH-T95) | 61cf3a6 |
| M.LNCH-T97 | 2026-10-31 | fix | closed | Hosted agent tab fails 'Failed to launch Claude: ... cannot find the file specified' when the Launcher's inherited PATH lacks claude's folder | — |
| M.LNCH-T98 | 2026-10-31 | fix | closed | Hosted agents inherit the Launcher's stale PATH, so their hooks fail ('python: command not found' at SessionStart); give the agent the live User+Machine PATH merged in, and print the exception type when a launch fails with an empty message | — |
| M.LNCH-T99 | 2026-10-31 | fix | closed | run.bat's Deploy & Run says 'Source repo not found at D:\Projects\MindAttic\MindAttic.Launcherun.ps1': the MAT-T68 rename wrote a raw CR for '\r' in '\run.ps1' (run.ps1 x2, README; ProcessLogger README x2), so the generated run.bat never finds run.ps1 | ceece77 RunScriptTextTests (3/3); deployed run.bat patched in place |
| M.LNCH-T100 | 2026-10-31 | chore | closed | Redeploy MindAttic.Launcher (run.ps1) to ship M.LNCH-T99 and the PATH-refresh fix | Deployed: exe built 17:32 from 7c8c47d (T97/T98 PATH fixes, T95 key); later commit ceece77 changes only run.ps1/README/tests, so run.ps1 found the build up to date and regenerated run.bat (RUN_PS1 correct) |
| M.LNCH-T101 | 2026-10-31 | fix | wont-do | Closing a person's Launcher tab doesn't reopen a fresh Launcher on the latest deployed build | portfolio reset: no repro detail; Orchestrator owns tab lifecycle |
| M.LNCH-T102 | 2026-10-31 | fix | closed | run.ps1 doesn't run the published exe with --write-settings-manifest (LAMP playbook step 7), so after a redeploy MindAttic Vault keeps showing the old settings manifest until the app next runs (found verifying M.VALT-T73) | 288c4db LampSettingsTests.RunPs1_WritesTheSettingsManifestAfterPublishing |
| M.LNCH-T103 | 2026-10-31 | chore | closed | Vault tab named after the repo: SettingsApp DisplayName 'MindAttic Launcher' -> 'MindAttic.Launcher' | M.VALT-T75 5f2d009 |
| M.LNCH-T104 | 2026-10-31 | docs | closed | Update USER_STORIES.md | — |
| M.LNCH-T105 | 2026-10-31 | chore | closed | Program.cs's SetExceptionHandler logs every command-execution exception (Log.Fatal) before printing the same red Error: line Spectre's default handler used to print and swallow, so an interactive-menu crash (e.g. Commit and sync) is finally diagnosable instead of leaving zero trace | — |
| M.LNCH-T106 | 2026-11-01 | feature | closed | Show whole-number version in Launcher header | — |
| M.LNCH-T107 | 2026-11-02 | fix | closed | Redeploy (was Restart): aware of Orchestrator-embedded vs plain-terminal menu, routes the embedded case through the Orchestrator pipe (IsMenu) instead of a detached wt window | WindowsTerminalLauncher.cs, MainMenuCommand.cs |
| M.LNCH-T108 | 2026-11-02 | fix | closed | Bughunt sweep, two passes: find and fix real bugs across tracked source (user request 2026-11-02) | — |
| M.LNCH-T109 | 2026-11-02 | fix | closed | Command pointer in .agent/commands said a literal $source instead of its legacy path (install.ps1 escaping bug fixed in MAT-T84); point it at the real source, or the global command when the project copy is gone | — |
| M.LNCH-T110 | 2026-11-02 | fix | closed | Fix the open item the 2026-11-02 bughunt left for decision (bootstrap clones into the repo's real-cased name) | — |
| M.LNCH-T111 | 2026-11-06 | feature | closed | Background watcher pins new MindAttic windows (terminals, Unity/Unreal, any .exe under the MindAttic tree) to virtual Desktop 1 when Vault's Default to Desktop 1 setting is on | a3effb0 |
| M.LNCH-T112 | 2026-11-06 | fix | closed | Fails on main: the build — D:\Projects\MindAttic.worktrees\MindAttic.Launcher\main-tests\MindAttic.Launcher\Commands\MainMenuCommand.cs(276,17): error CS0117: 'WindowsTerminalLauncher.Tab' does not contain a definition for 'IsMenu' [D:\Projects\MindAttic.worktrees\MindAttic.Launcher\main-tests\MindAttic.Launcher\MindAttic.... (landed on main since the last green run: tickets M.VALT-T90, M.LNCH-T111 in a3effb0 Background watcher pins new MindAttic windows (terminals, Unity/Unreal, any .exe under the workspace tree) to virtual Desktop 1 via Ciantic/VirtualDesktopAccessor, gated on Vault's Default to Desktop 1 setting (M.VALT-T90) (M.LNCH-T111)) | passes on main@ba00641 |
| M.LNCH-T113 | 2026-11-06 | feature | closed | placeholder-check-prefix-will-delete | — |
| M.LNCH-T114 | 2026-11-06 | feature | closed | WhoIsUsing roster can't tell apart two Claude logins under the same person's name | M.LNCH-T71 |
| M.LNCH-T115 | 2026-11-07 | feature | closed | Auto-bump csproj whole-number Version on every successful redeploy in run.ps1 | run.ps1 Step-Version/Restore-Version, dry-run verified against scratch csproj copy (bump + failure revert + no-BOM) |
| M.LNCH-T116 | 2026-11-07 | feature | closed | Move whole-number Version bump from run.ps1 (per-redeploy) to a git pre-commit hook (per-commit, folded into the same commit) | .githooks/pre-commit + pre-commit-bump-version.ps1, wired via setup.ps1's core.hookspath; verified end-to-end in a disposable scratch git repo (two commits bumped 1->2->3, each fold into its own commit) |
| M.LNCH-T117 | 2026-11-07 | feature | wont-do | Skip the pre-commit version bump on --amend/-c/-C (reused commit identity, not a new logical change) | Tried prepare-commit-msg amend-skip; reverted - git classifies 'git commit --amend -m ...' (the common case) as an ordinary 'message' commit, so detection silently fails. Documented in README.md 'Whole-number versioning'; every commit including amend bumps by one (M.LNCH-T116). |
| M.LNCH-T118 | 2026-11-07 | fix | closed | Unscoped Launcher silently auto-picks whoever's email is signed in to the shared global ~/.claude.json, misattributing CLIs to the wrong person | 8d5caa5 |
| M.LNCH-T119 | 2026-11-07 | feature | closed | Desktop double-click launch (unscoped, no --account) always prompts WhoIsUsing instead of silently auto-picking | WhoIsUsingPrompt.cs Resolve() no longer auto-picks a single active roster member; WhoIsUsingTests.Resolve_still_asks_with_exactly_one_active_member, Resolve_returns_null_when_the_one_member_asked_declines |
| M.LNCH-T120 | 2026-11-10 | feature | wont-do | Create Repo under the Open Project tab (beside Commit & Sync): Name, Public/Private, optional Description, made on the signed-in GitHub account and opened as a project | portfolio reset: owner is cutting repo count; new repos go through clone-repo.ps1 |
| M.LNCH-T121 | 2026-11-10 | chore | closed | Crash recovery: install the shared commit-msg hook forwarder (.githooks/commit-msg) and commit the command-catalog sync (.agent/commands/*.md) plus docs/USER_STORIES.md regen left uncommitted by the session crash | — |
| M.LNCH-T122 | 2026-11-10 | fix | closed | Launching MindAttic.Launcher outside the Orchestrator (desktop/shortcut) shows a 'launched externally, it will show up somewhere else' error instead of opening its menu | 24f3ad0 |
| M.LNCH-T123 | 2026-11-11 | chore | wont-do | Clean up and fix the Launcher: hunt real bugs, dead code and broken menus, fix what's found | portfolio reset: generic cleanup sweep |
| M.LNCH-T124 | 2026-11-11 | fix | wont-do | Launcher died 2026-11-06 03:40 (C:\Apps\MindAttic.Launcher, .NET 10.0.6): Serilog Log.Fatal in Program.Main threw TypeInitializationException for System.Diagnostics.Activity (FileNotFoundException System.Diagnostics.Tracing 10.0.0.0), so the fatal path itself crashed and the original error was lost; fix the deploy's missing runtime assembly and make the last-chance log not throw (for M.ORCH-T1611) | portfolio reset: stale: crash was in the retired C:\Apps framework-dependent deploy; R: Release is self-contained |
| M.LNCH-T125 | 2026-11-16 | feature | closed | Open Command Prompt (Admin) and Open PowerShell (Admin) must open as a tab inside the Orchestrator dashboard (a CLI tab), not an external wt window; likewise every selectable project (the project menu, not the user's right-click menu) must open in a CLI tab, never externally | 5a18bf8 |
| M.LNCH-T126 | 2026-11-16 | fix | closed | Fails on main: MindAttic.Launcher.Tests.WindowsTerminalLauncherTests.A_utility_tab_always_opens_wt_even_when_embedded — System.InvalidOperationException : a non-agent-host tab must not touch the pipe (landed on main since the last green run: tickets M.LNCH-T125 in 5a18bf8 Open Command Prompt (Admin), Open PowerShell (Admin) and a project's Run Command now open as CLI tabs in the Orchestrator's dashboard instead of an external wt window (M.LNCH-T125)) | bad3001 |
| M.LNCH-T127 | 2026-11-17 | docs | closed | Update USER_STORIES.md | — |
| M.LNCH-T128 | 2026-11-17 | chore | closed | Nightly backup: also back up the localhost SQL instance, upload the Databases folder to Azure Blob (db-backups), find why recent runs end 0x40010004 with no databases | — |
| M.LNCH-T129 | 2026-11-17 | fix | closed | Fails on main: MindAttic.Launcher.Tests.LampSettingsTests.ManifestShowsCollectionsWithTheirFieldsAndHidesExtensionData — Assert.That(m.Fields.Select(f => f.Property), Is.EquivalentTo(new[] { "windowsTerminalSettingsPath", "agentProviders", "projects", "discoveryIgnore" })) Expected: equivalent to < "windowsTerminalSettingsPath", "agentProviders", "projects", "discoveryIgnore" > But was: < "windowsTerminalSettingsPa... (landed on main since the last green run: tickets M.LNCH-T128, M.LNCH-T127, M.LNCH-T125 in 50ab5f5 Nightly backup: back up every database on localhost as well as LocalDB, run the databases before the long file copy, and upload the night's Databases folder to Azure blob storage with pruning (M.LNCH-T128); a4763e4 Update USER_STORIES.md (M.LNCH-T127); 5a18bf8 Open Command Prompt (Admin), Open PowerShell (Admin) and a project's Run Command now open as CLI tabs in the Orchestrator's dashboard instead of an external wt window (M.LNCH-T125)) | c6af257 |
| M.LNCH-T130 | 2026-11-17 | fix | closed | Fails on main: MindAttic.Launcher.Tests.LampSettingsTests.EverySettingHasItsOwnTest — backupSqlInstances Assert.That(tested.Any(t => t.StartsWith("Setting_" + char.ToUpperInvariant(field.Property[0]) + field.Property[1..] + "_")), Is.True) Expected: True But was: False (landed on main since the last green run: tickets M.LNCH-T128, M.LNCH-T127, M.LNCH-T125 in 50ab5f5 Nightly backup: back up every database on localhost as well as LocalDB, run the databases before the long file copy, and upload the night's Databases folder to Azure blob storage with pruning (M.LNCH-T128); a4763e4 Update USER_STORIES.md (M.LNCH-T127); 5a18bf8 Open Command Prompt (Admin), Open PowerShell (Admin) and a project's Run Command now open as CLI tabs in the Orchestrator's dashboard instead of an external wt window (M.LNCH-T125)) | b6e416c |
| M.LNCH-T131 | 2026-11-17 | feature | closed | Discover and roster repos under the GunGreenEyes workspace root too, exempt from the wip-topic tag filter since they aren't MindAttic/GitHub-tagged repos | commit 5a5628e |
| M.LNCH-T132 | 2026-11-17 | chore | closed | Move the Launcher from MindAttic.Tickets 3.0.0 to 6.0.0 ahead of the ticket database's cutover to Azure SQL (only the 6.0.0 library handles Azure: no CREATE DATABASE/BACKUP, Entra tokens, schema 9) | — |
| M.LNCH-T133 | 2026-11-18 | feature | closed | Nightly backup: the local SQL Server step is a clean skip when BackupSqlInstances is empty or an instance is unreachable (no local SQL Server after the Azure cutover) | d075b23 |
| M.LNCH-T134 | 2026-11-18 | fix | wont-do | Commit and Sync shows only the word 'Error' with no detail | duplicate of M.LNCH-T135, which carries the landed commit 59d429e |
| M.LNCH-T135 | 2026-11-18 | fix | closed | Commit and Sync showed only the word 'Error' with no detail (run.ps1 published Launcher self-contained despite --self-contained false, dropping runtime facade DLLs) | — |
| M.LNCH-T136 | 2026-11-21 | feature | wont-do | Launcher gets an Azure menu; first item Kickstart wakes a sleeping Azure web app and its serverless SQL database (same as /kickstart), per app or all, showing each app's state and URL | portfolio reset: Azure decommissioned (MAT-T297) |
| M.LNCH-T137 | 2026-11-21 | fix | wont-do | Launcher Backup exports a project's database to .sql from its Azure SQL database (local SQL Server is retired); audit the Launcher for every other place still expecting local SQL Server (settings sqlServer/databases, restore, connection strings) | portfolio reset: Azure decommissioned (MAT-T297); local SQL is the system again |
| M.LNCH-T138 | 2026-11-21 | fix | closed | Deployed MindAttic.Launcher.exe missing: run.bat fails with CommandNotFoundException | already done: a9cde66 run menu; R:\MindAttic\Apps\MindAttic.Launcher\Release\MindAttic.Launcher.exe present |
| M.LNCH-T139 | 2026-11-22 | chore | closed | 2026-11-22 morning | — |
| M.LNCH-T140 | 2026-11-22 | chore | closed | Stop Launcher's own DesktopPinWatcher once the Orchestrator hosts it (M.ORCH-T2030): drop its start in Commands\MainMenuCommand.cs and delete DesktopPinWatcher/VirtualDesktops/DesktopPinPolicy + the vendored dll from MindAttic.Launcher; builds, one watcher system-wide | d2b6479 |
| M.LNCH-T141 | 2026-11-22 | fix | closed | launcher host: accept --model <id> for one session, so the Orchestrator's Open Project model pick (M.ORCH-T2041) no longer has to rewrite the provider's command in settings.json for every later tab | 5a5d8ca25eec6e33b29cb8b1edc331b0c769208e |
| M.LNCH-T142 | 2026-11-22 | fix | closed | launcher host: accept --agent <id> and set MINDATTIC_AGENT_ID in the CLI's environment, so Orchestrator-started global-login Windows Terminal tabs carry their stable agent id (M.ORCH-T1743 gap) | 5cc7c08 |
| M.LNCH-T143 | 2026-11-24 | fix | wont-do | Hunt the whole repo for real bugs with no time limit and fix every confirmed one | portfolio reset: generic bughunt sweep |
| M.LNCH-T144 | 2026-11-25 | feature | wont-do | Replace MindAttic.Launcher run.ps1 (248 lines, deploys to C:\Apps\MindAttic.Launcher) with a thin wrapper over the shared deploy-lib.ps1 plus a generated run.bat: Redeploy builds Debug and Release into R:\MindAttic\Apps\MindAttic.Launcher\{Debug,Release}, Run Debug and Run Release launch them. Outcome: both exes exist and launch, and Release is a self-contained single file | duplicate of MAT-T288 (double-run filing by the planner, 2026-11-25) |
| M.LNCH-T145 | 2026-11-25 | feature | closed | Replace MindAttic.Launcher run.ps1 (248 lines, deploys to C:\Apps\MindAttic.Launcher) with a thin wrapper over the shared deploy-lib.ps1 plus a generated run.bat: Redeploy builds Debug and Release into R:\MindAttic\Apps\MindAttic.Launcher\{Debug,Release}, Run Debug and Run Release launch them. Outcome: both exes exist and launch, and Release is a self-contained single file | a9cde66 |
| M.LNCH-T146 | 2026-11-25 | chore | closed | Delete the old MindAttic.Launcher deploys C:\Apps\MindAttic.Launcher and C:\Apps\MindAttic\MindAttic.Launcher (if present) now that the R:\ deploy runs. Outcome: neither folder exists and the Launcher starts from R:\ | — |
| M.LNCH-T147 | 2026-11-25 | chore | wont-do | Delete the old MindAttic.Launcher deploys C:\Apps\MindAttic.Launcher and C:\Apps\MindAttic\MindAttic.Launcher (if present) now that the R:\ deploy runs. Outcome: neither folder exists and the Launcher starts from R:\ | duplicate of M.LNCH-T146 (double-run filing by the planner, 2026-11-25) |
| M.LNCH-T148 | 2026-11-26 | fix | closed | ExePath.DeployDir (agent tabs launch from it) and MainMenuCommand comments still point at C:\Apps\MindAttic.Launcher after the R:\MindAttic\Apps move (M.LNCH-T145); point at the R: Release copy; also verify Commit and Sync works from the self-contained R: Release (M.LNCH-T135 said self-contained broke git/process calls; if so set SelfContained false) | 58ef711 |
| M.LNCH-T149 | 2026-11-26 | fix | closed | In-app Redeploy (run.ps1 -WaitPid) restarts the new menu straight from R:\MindAttic\Apps\MindAttic.Launcher\Release, so tabs that menu opens run from Release and the next redeploy's staging swap stops them; start it from a per-build run copy like the Orchestrator's LauncherRunCopy (M.ORCH-T2285, 948a3d82) | dec96bc65aabe947171af2c1253e62455bcb770f |
| M.LNCH-T150 | 2026-11-26 | chore | closed | Verify the MindAttic.Launcher R: deploy end to end: run.ps1 -Redeploy, then Run Debug and Run Release each start R:\MindAttic\Apps\MindAttic.Launcher\{Debug,Release}\MindAttic.Launcher.exe, and no shortcut, scheduled task or Orchestrator link still starts C:\Apps\MindAttic.Launcher. Outcome: a note on this ticket that both builds launch, so M.LNCH-T146 can delete the C: copy | — |
| M.LNCH-T151 | 2026-11-27 | feature | open | The Launcher runs from R:\MindAttic\Apps, its docs and comments describe that layout, and no C: copy remains | — |
| M.LNCH-T152 | 2026-11-27 | feature | closed | Both R: builds launch and nothing still starts a C: copy. | children done |
| M.LNCH-T153 | 2026-11-27 | feature | closed | C:\Apps\MindAttic.Launcher is deleted. | children done |
| M.LNCH-T154 | 2026-11-27 | feature | open | The nightly backup needs no Azure, and its menu tells the truth. | — |
| M.LNCH-T155 | 2026-11-27 | feature | open | The nightly backup no longer uploads to Azure blob storage. | — |
| M.LNCH-T156 | 2026-11-27 | feature | closed | User-facing backup text names MindAttic.Scheduler, not WatchDog. | children done |
| M.LNCH-T157 | 2026-11-27 | feature | open | Each provider CLI gets its key or login at launch and after a login move. | — |
| M.LNCH-T158 | 2026-11-27 | feature | closed | Every provider CLI receives its Vault API key. | children done |
| M.LNCH-T159 | 2026-11-27 | feature | open | A restart-resume onto another login also switches the OAuth token. | — |
| M.LNCH-T160 | 2026-11-27 | feature | wont-do | README, BIBLE and code comments state today's truth. | MAT-T462: bucket dissolved; children moved to M.LNCH-T151 (T161, T162) |
| M.LNCH-T161 | 2026-11-27 | feature | open | docs/overview.md and docs/BIBLE.md match the code after the R: cutover and Azure removal. | — |
| M.LNCH-T162 | 2026-11-27 | feature | open | Code comments name the current Orchestrator exes. | — |
| M.LNCH-T163 | 2026-11-27 | chore | open | Remove the nightly backup's Azure blob upload step: AzureBlobBackupService, its BackupCommand call and the BackupUpload* settings (and their LampSettingsTests/manifest entries); the local dated backup folder stays the backup. Azure is decommissioned (MAT-T297). | — |
| M.LNCH-T164 | 2026-11-27 | docs | open | docs/overview.md and docs/BIBLE.md state current truth (README.md is a generated wiki pointer since M.LNCH-T167): Release installs to R:\MindAttic\Apps\MindAttic.Launcher (self-contained), CLIs open as Orchestrator-hosted tabs, roster = GitHub repos tagged wip (plus the GunGreenEyes root), backup is local-only, no Azure menu; drop the MindAttic.Mobile, Bob, WatchDog and C:\Apps references | — |
| M.LNCH-T165 | 2026-11-27 | docs | open | OrchestratorCli.cs (and any other comment) still names MindAttic.Orchestrator.exe as the dashboard; name MindAttic.Orchestrator.Desktop.exe / the orchestrator CLI as they are today. Comment-only change. | — |
| M.LNCH-T166 | 2026-11-29 | feature | closed | Replace the README-rendered GitHub Page with a marketing brochure (.github/brochure.json, shared Agency generator, MAT-T356) | 5da07a8 |
| M.LNCH-T167 | 2026-11-29 | chore | closed | README.md becomes the standard short pointer to the repo's MindAttic docs wiki page; its full content moves to docs/overview.md, the wiki front page (MAT-T355) | — |
| M.LNCH-T168 | 2026-11-30 | feature | closed | Open any project in an agent CLI tab, from the menu or the host command | built: HostAgentCommand, OpenProjectMenu, TermHostLauncher |
| M.LNCH-T169 | 2026-11-30 | feature | closed | mindattic host roots a chosen agent CLI in a repo | built: Commands/HostAgentCommand.cs |
| M.LNCH-T170 | 2026-11-30 | feature | closed | host --name <Project> [--provider] roots the agent in the repo; no --provider uses the first-listed one | built: AgentProviderRegistryTests.Current_is_the_first_configured_provider |
| M.LNCH-T171 | 2026-11-30 | feature | closed | An unknown --provider, empty RunCommand or missing project exits non-zero (4/2/1), never falls back (M.LNCH-LAW-1) | built: HostAgentCommand.cs exit codes; SetModel_unknown_key_throws |
| M.LNCH-T172 | 2026-11-30 | feature | closed | A provider RunCommand with quoted or escaped arguments splits into argv correctly | built: CommandLineParserTests |
| M.LNCH-T173 | 2026-11-30 | feature | closed | The menu opens a project in a fresh tab with the CLI picked for this launch | built: Menus/OpenProjectMenu.cs |
| M.LNCH-T174 | 2026-11-30 | feature | closed | Opening a project asks which CLI (Claude, Codex, Gemini, Kimi) every time and saves nothing | built: Defaults_order_is_Claude_Codex_Gemini_Kimi; OpenProjectMenu.PickProvider |
| M.LNCH-T175 | 2026-11-30 | feature | closed | Settings sets or clears the --model each provider runs with, rewriting RunCommand in place | built: ProviderModelTests, SetModel_* tests |
| M.LNCH-T176 | 2026-11-30 | feature | closed | Tabs show busy or idle and accept broadcast input | built: TitlePinner, RemoteControlBroadcaster |
| M.LNCH-T177 | 2026-11-30 | feature | closed | Busy glyph in the tab title and per-tab pipe broadcast | built: TitlePinnerTests, RemoteControlBroadcasterTests |
| M.LNCH-T178 | 2026-11-30 | feature | closed | A host tab shows a busy glyph while the agent works or a background shell runs | built: TitlePinnerTests (LooksBusy_*, HasBackgroundShell_*) |
| M.LNCH-T179 | 2026-11-30 | feature | closed | Text such as /remote-control is sent to every running host tab of a provider through per-tab named pipes | built: RemoteControlBroadcasterTests |
| M.LNCH-T180 | 2026-11-30 | feature | closed | Commit and push one or every project | built: CommitCommand, GitService |
| M.LNCH-T181 | 2026-11-30 | feature | closed | Commit and push with an automatic message, never past a broken status | built: GitServiceTests |
| M.LNCH-T182 | 2026-11-30 | feature | closed | Commit and push one or all projects, with a message composed from git status when none is given | built: GitServiceTests (AutoMessage_*, Status_codes_classified_correctly) |
| M.LNCH-T183 | 2026-11-30 | feature | closed | A missing path, non-repo or timeout is reported as unknown, never clean | built: Status_with_error_is_not_clean_and_short_returns_error |
| M.LNCH-T184 | 2026-11-30 | feature | closed | A real workspace backup, its restore, and a new-machine bootstrap | built: BackupService, SqlBackupService, SqliteBackupService, AppDataBackupService, restore, bootstrap |
| M.LNCH-T185 | 2026-11-30 | feature | closed | Files, SQL Server, SQLite and AppData into one dated folder | built: Services/*Backup*.cs |
| M.LNCH-T186 | 2026-11-30 | feature | closed | Backup writes to <date>, <date>_a .. _z and never collides | built: BackupServiceTests.ResolveTargetFolder_* |
| M.LNCH-T187 | 2026-11-30 | feature | closed | A cancelled backup reports failure even on a success exit code | built: ComputeOk_reports_failure_when_cancelled_even_on_a_success_code |
| M.LNCH-T188 | 2026-11-30 | feature | closed | Every configured database gets a checksummed copy-only BACKUP DATABASE, namespaced by server | built: SqlBackupServiceTests |
| M.LNCH-T189 | 2026-11-30 | feature | closed | Every configured SQLite database gets a .dump, never run against a missing file | built: SqliteBackupServiceTests |
| M.LNCH-T190 | 2026-11-30 | feature | closed | AppData\MindAttic is zipped beside the backup; the robocopy snapshot skips bin/obj noise | built: AppDataBackupServiceTests, Exclude_lists_match_original_PS_launcher |
| M.LNCH-T191 | 2026-11-30 | feature | closed | backup --keep N prunes older dated folders with their collision siblings | built: ResolveStaleFolders_* tests |
| M.LNCH-T192 | 2026-11-30 | feature | closed | Restore a dated backup; set up a new machine from nothing | built: restore and bootstrap commands |
| M.LNCH-T193 | 2026-11-30 | feature | closed | restore --from restores AppData, every .bak and every SQLite dump, force-replacing an existing database | built: SqlRestoreServiceTests, SqliteRestoreServiceTests, AppDataBackupServiceTests.Restore_* |
| M.LNCH-T194 | 2026-11-30 | feature | closed | bootstrap installs sqlcmd, LocalDB and the agent CLIs via winget without reinstalling | built: PrerequisiteService EnsureHard_* tests |
| M.LNCH-T195 | 2026-11-30 | feature | closed | bootstrap clones every wip-tagged repo not on disk and pulls the rest | built: WorkspaceCloneService tests (CloneAll_*) |
| M.LNCH-T196 | 2026-11-30 | feature | closed | The nightly backup task is visible and toggleable in the Launcher | built: Menus/ScheduledBackupMenu.cs |
| M.LNCH-T197 | 2026-11-30 | feature | closed | The menu shows the nightly task registered, enabled, last and next run, and toggles it | built: ParseQueryCsv_* tests |
| M.LNCH-T198 | 2026-11-30 | feature | closed | Which repos appear, how they look, and where settings live | built: ProjectDiscovery, GitHubTopicRepos, SettingsStore |
| M.LNCH-T199 | 2026-11-30 | feature | closed | The roster is the wip-tagged repos, discovered automatically | built: ProjectDiscovery, ProjectRoster, GitHubTopicRepos |
| M.LNCH-T200 | 2026-11-30 | feature | closed | Unregistered git repos under the workspace root are offered for adding | built: FindUnregistered_* tests |
| M.LNCH-T201 | 2026-11-30 | feature | closed | Tab titles strip a shared dot-prefix and prefer an explicit alias | built: ProjectTests.TabTitle_* |
| M.LNCH-T202 | 2026-11-30 | feature | closed | Adding a project picks a colour and writes its Windows Terminal scheme idempotently | built: WindowsTerminalSchemesTests, ColorPaletteTests |
| M.LNCH-T203 | 2026-11-30 | feature | closed | The roster shows only repos tagged wip on GitHub, never archived ones | built: GitHubTopicRepos FetchAsync_* tests |
| M.LNCH-T204 | 2026-11-30 | feature | closed | Settings round-trip through MindAttic.Vault without loss | built: SettingsStore |
| M.LNCH-T205 | 2026-11-30 | feature | closed | Settings save through Vault keep unknown keys; a legacy settings.json seeds Vault once | built: SettingsStoreTests |
| M.LNCH-T206 | 2026-11-30 | feature | closed | Agent CLIs, roster, discovery ignores and the WT path are edited in MindAttic Vault | built: c930166 (M.LNCH-T94, LAMP) |
| M.LNCH-T207 | 2026-11-30 | feature | closed | Each CLI starts as the right person with the right key | built: ProviderCredentials, WhoIsUsing, TermHostLauncher |
| M.LNCH-T208 | 2026-11-30 | feature | closed | Who is using the Launcher and which key each CLI gets | built: ProviderCredentialsTests, ClaudeAuthStatusTests |
| M.LNCH-T209 | 2026-11-30 | feature | closed | Each provider CLI gets its Vault key at launch; an active claude.ai login always wins | built: ProviderCredentialsTests, KimiConfigSyncTests, ClaudeAuthStatusTests |
| M.LNCH-T210 | 2026-11-30 | feature | closed | The menu header tells the truth and the app deploys itself | built: ClaudeStatusService, BuildFreshness, run.ps1 |
| M.LNCH-T211 | 2026-11-30 | feature | closed | Usage, pace, version and freshness in the header; run.ps1 deploys to R: | built: MainMenuCommand header, run.ps1 |
| M.LNCH-T212 | 2026-11-30 | feature | closed | The menu warns when the running build is older than the latest commit | built: BuildFreshnessTests |
| M.LNCH-T213 | 2026-11-30 | feature | closed | run.ps1 publishes Debug and Release to R:\MindAttic\Apps\MindAttic.Launcher and runs either | built: a9cde66, dec96bc (M.LNCH-T145, T149) |
| M.LNCH-T214 | 2026-11-30 | feature | closed | A Tickets menu shows open tickets, repo state and ticket-log checks across the workspace | built: Menus/TicketsMenu.cs |
| M.LNCH-T215 | 2026-11-30 | feature | open | The Launcher has no Azure menu or Kickstart service now Azure is decommissioned | — |
| M.LNCH-T216 | 2026-11-30 | chore | open | Remove Menus/AzureMenu.cs, KickstartService and the Azure main-menu row (MainMenuCommand.cs); docs/overview.md drops the Azure menu. Azure is decommissioned (MAT-T297). | — |
| M.LNCH-T217 | 2026-11-30 | feature | open | The interactive menus and command exit codes are tested, closing RFC 0001 | — |
| M.LNCH-T218 | 2026-11-30 | feature | open | The Open Project Tab flow builds a pure, tested tab spec (RFC 0001 option A) | — |
| M.LNCH-T219 | 2026-11-30 | feature | open | Extract OpenProjectMenu tab-spec assembly (project + provider -> title, colour, scheme, working dir, command) into a pure helper with unit tests (M.LNCH-US-A5) | — |
| M.LNCH-T220 | 2026-11-30 | feature | open | The per-launch provider picker is a pure seam with tests for ordering and no persistence (M.LNCH-US-A3) | — |
| M.LNCH-T221 | 2026-11-30 | feature | open | Backup, Commit, Settings and Tickets menus have smoke tests through injectable seams | — |
| M.LNCH-T222 | 2026-11-30 | feature | open | Smoke tests drive the Backup, Commit and Settings menus through injected services, asserting no prompt strings | — |
| M.LNCH-T223 | 2026-11-30 | feature | open | The Tickets menu reads open tickets and repo state through a seam with tests | — |
| M.LNCH-T224 | 2026-11-30 | feature | open | host and commit exit codes are asserted end to end | — |
| M.LNCH-T225 | 2026-11-30 | feature | open | Tests assert host exits 4 for an unknown --provider, 2 for an empty RunCommand and 1 for a missing project (M.LNCH-US-A2) | — |
| M.LNCH-T226 | 2026-11-30 | feature | open | mindattic commit runs against a temporary git repo and its exit codes and pushes are asserted | — |
| M.LNCH-T227 | 2026-11-30 | feature | open | Docs current and the owner signs off the finished launcher | — |
| M.LNCH-T228 | 2026-11-30 | feature | open | docs/overview.md, BIBLE verified state and SPEC record 1.1; USER_STORIES has no partial story left | — |
| M.LNCH-T229 | 2026-11-30 | feature | open | Owner hands-on: open, commit, back up and restore from the R: Release build and sign off | — |
| M.LNCH-T230 | 2026-12-01 | fix | open | orchestrator org start under memory pressure: the Launcher-hosted CLI starts, draws 132 bytes and hangs (no Claude session, never registers with the daemon) until it exits code 1 about 40 minutes later; seen on 7 launches 2026-12-01 00:06-01:14 while free RAM was 3-4 GB and SQL Server timed out (ClaudeActivity last-error). A launch that does not register within a minute or two should fail fast with its reason | — |
| M.LNCH-T231 | 2026-12-01 | fix | open | MindAttic.Launcher 'backup --keep 30' started 2026-12-01 03:55 was still running 9+ hours later with under 100 s CPU and 19 MB (hung, not working); it holds run.ps1's busy gate, so a Launcher redeploy (MAT-T289) waits on it. A backup should finish or fail within a bounded time and say why; check whether it also blocks interactive host starts (M.LNCH-T230) | — |
| M.LNCH-T232 | 2026-12-01 | fix | open | kickstart.ps1 was deleted from MindAttic.Agency (MAT-T253, Azure decommissioned MAT-T297); confirm the backup path (M.LNCH-T137, -Database flag) and the Azure menu (-Json, M.LNCH-T136) no longer shell out to it, and remove/replace any remaining call | — |
| M.LNCH-T233 | 2026-12-01 | chore | open | Where a non-epic ticket filed without a parent is seated and flagged, so none enters the plan unseated; move its children to where they really belong | — |
| M.LNCH-T234 | 2026-12-01 | chore | open | Where a non-epic ticket filed without a parent is seated and flagged, so none enters the plan unseated; move its children to where they really belong | — |
| M.LNCH-T235 | 2026-12-02 | feature | closed | When the owner opens a CLI (Launcher or Orchestrator) for a roster repo that isn't on this machine yet, clone it first through mindattic-agent-standard/clone-repo.ps1, then start the CLI there (owner 2026-12-02) | f5722a6 |
| M.LNCH-T236 | 2026-12-02 | fix | wont-do | Fails on main: MindAttic.Launcher.Tests.LampSettingsTests.EverySettingHasItsOwnTest — cloneRepoTimeoutMinutes Assert.That(tested.Any(t => t.StartsWith("Setting_" + char.ToUpperInvariant(field.Property[0]) + field.Property[1..] + "_")), Is.True) Expected: True But was: False (landed on main since the last green run: tickets M.LNCH-T235 in f5722a6 Clone a roster repo that isn't on this machine yet before opening its CLI (M.LNCH-T235)) | superseded by M.LNCH-T239: bisected to f5722a6 |
| M.LNCH-T237 | 2026-12-02 | fix | wont-do | Fails on main: MindAttic.Launcher.Tests.LampSettingsTests.ManifestShowsCollectionsWithTheirFieldsAndHidesExtensionData — Assert.That(m.Fields.Select(f => f.Property), Is.EquivalentTo(new[] { "windowsTerminalSettingsPath", "agentProviders", "projects", "discoveryIgnore", "backupAzureSqlWakeTimeoutSeconds", "backupUploadEnabled", "backupUploadStorageAccount", "backupUploadContainer", "backupUploadKeepNights", "backup... (landed on main since the last green run: tickets M.LNCH-T235 in f5722a6 Clone a roster repo that isn't on this machine yet before opening its CLI (M.LNCH-T235)) | superseded by M.LNCH-T240: bisected to f5722a6 |
| M.LNCH-T238 | 2026-12-02 | feature | closed | Read the workspace root and Temp/Cache folder from MINDATTIC_WORKSPACE / MINDATTIC_TEMP, then %LOCALAPPDATA%\MindAttic\Setup\setup.json (Workspace, TempFolder), then today's D:\Projects\MindAttic\ and R:\, instead of hardcoding them (epic M.ORCH-T2619) | efc9811 |
| M.LNCH-T239 | 2026-12-02 | fix | closed | Fails on main: MindAttic.Launcher.Tests.LampSettingsTests.EverySettingHasItsOwnTest — cloneRepoTimeoutMinutes Assert.That(tested.Any(t => t.StartsWith("Setting_" + char.ToUpperInvariant(field.Property[0]) + field.Property[1..] + "_")), Is.True) Expected: True But was: False (bisected to f5722a6 "Clone a roster repo that isn't on this machine yet before opening its CLI (M.LNCH-T235)" on main, reopening M.LNCH-T235's work: fix what that commit changed so this passes again; bisected from the last green 61cf3a6 in 0 steps) | 6101eff |
| M.LNCH-T240 | 2026-12-02 | fix | closed | Fails on main: MindAttic.Launcher.Tests.LampSettingsTests.ManifestShowsCollectionsWithTheirFieldsAndHidesExtensionData — Assert.That(m.Fields.Select(f => f.Property), Is.EquivalentTo(new[] { "windowsTerminalSettingsPath", "agentProviders", "projects", "discoveryIgnore", "backupAzureSqlWakeTimeoutSeconds", "backupUploadEnabled", "backupUploadStorageAccount", "backupUploadContainer", "backupUploadKeepNights", "backup... (bisected to f5722a6 "Clone a roster repo that isn't on this machine yet before opening its CLI (M.LNCH-T235)" on main, reopening M.LNCH-T235's work: fix what that commit changed so this passes again; bisected from the last green 61cf3a6 in 0 steps) | 6101eff (landed with M.LNCH-T239) |
| M.LNCH-T241 | 2026-12-03 | chore | closed | Commit regenerated USER_STORIES; unstage a stale staged csproj version downgrade (45 to 34) that the working tree had already undone (MAT-T541) | 3402556 |
| M.LNCH-T242 | 2026-12-03 | feature | closed | SetupConfig reads the Release folder (MINDATTIC_RELEASE, setup.json ReleaseFolder, default <Temp>\Apps) for deployed apps (MAT-T550) | ab32722 |
| M.LNCH-T243 | 2026-12-03 | fix | closed | Launcher deploy dir is SetupConfig.ReleaseAppFolder; drop AppsRoot\..\Release and C:\Apps paths; redeploy (MAT-T550) | 5e6e6e9 |
| M.LNCH-T244 | 2026-12-04 | chore | open | Launcher SetupConfig, ExePath extra roots, Prose Hub lookup, setup.ps1 and run.ps1 use the configured folders, not D:/R: | — |
| M.LNCH-T245 | 2026-12-04 | docs | open | Launcher docs name the old C:\Apps\MindAttic.Orchestrator path | — |
| M.LNCH-T246 | 2026-12-05 | feature | open | MS-76 check #2 (exists) fails: R:\MindAttic\Apps\MindAttic.Launcher\Release\MindAttic.Launcher.exe exists and C:\Apps\MindAttic.Launcher does not | — |
| M.LNCH-T247 | 2026-12-09 | feature | open | The Launcher navigates the nested repo hierarchy and, per project, opens an agent CLI, releases the app locally or publishes it online (owner request 2026-12-09) | — |
| M.LNCH-T248 | 2026-12-09 | feature | open | Project action screen offers Release (release-app.ps1), Publish site/app (MindAttic.Deploy) and Publish mod (/publish in an agent tab), routed by the repo's kind | — |
| M.LNCH-T249 | 2026-12-09 | feature | closed | ShipTargets: resolve a project's kind (workspace-repos.json), Deploy sites/apps whose sourceDir is in it (projects.json), and mod configs; build the release/publish commands | 8694ba3 |
| M.LNCH-T250 | 2026-12-09 | feature | closed | ProjectActionMenu: Release, Release dry run, Publish <slug>, Publish mod rows, each confirmed and run in its own tab | 091c492 |
| M.LNCH-T251 | 2026-12-09 | feature | closed | Main menu Release & Publish: release every app, publish every site/app through MindAttic.Deploy, each with a dry run | a81837c |
| M.LNCH-T252 | 2026-12-09 | feature | closed | Open Project Tab shows each repo's kind and lets you type to jump straight to a repo anywhere in the nested hierarchy | tasks closed |
| M.LNCH-T253 | 2026-12-09 | feature | closed | Open Project Tab: kind tag on each project row, a Search row that filters the whole roster by name | bfcd829 |
| M.LNCH-T254 | 2026-12-09 | docs | closed | BIBLE, SPEC, RELEASE and overview say the Launcher fronts /release and /publish (it calls release-app.ps1 and MindAttic.Deploy; it still owns no deploy pipeline) | 8c1f176 |
| M.LNCH-T255 | 2026-12-09 | feature | open | Ship a project from its menu works as one: wire its stories together and prove the feature's acceptance end to end | — |
| M.LNCH-T256 | 2026-12-09 | feature | open | Off Windows, the Launcher sends on the Orchestrator's Terminals pipe by its raw name, but the Orchestrator now opens that pipe as a socket in <data folder>/pipes (Platform IpcPipes.Name, M.ORCH-T4642): map the name the same way before connecting, so the Launcher reaches it on Linux and macOS | — |
| M.LNCH-T257 | 2026-12-13 | fix | open | Electron sidebar: restore WPF user-tree layout (expand arrows, user icon+name, resource container, ellipsis, CLI rename menu); fix 'who's using' to use email not alias; restore 5h/pacing chart | user report 2026-12-13 |
| M.LNCH-T258 | 2026-12-13 | chore | open | MindAttic.Orchestrator is now MindAttic.Helm (M.ORCH-T4930/T4935): the main menu opens Helm's dashboard (R:\Apps\MindAttic.Helm\Electron\MindAttic.Helm.Electron.exe), ClaudeStatusService reads MindAttic.Helm\data\orchestrator.db, and the account catalog calls helm (orchestrator stays as fallback until every node runs Helm) | — |
| M.LNCH-T259 | 2026-12-14 | feature | closed | In MindAttic.Launcher, Services/ClaudeAccounts.cs, AccountScope.cs and LoginLook.cs: the Launcher reads this machine's logins (email, name, colour, signed in, locked, usage) from the engine's logins bus kind (M.ORCH-T4978) or orchestrator accounts --json instead of scanning .claude-accounts and keeping its own LoginLook copy, and scans only when the engine isn't installed. Outcome: build passes; the Launcher's account menu matches Helm's logins | 12abfb691c85120994ff270f41924b333eadd2a0 |
| M.LNCH-T260 | 2026-12-14 | feature | closed | In MindAttic.Launcher, Menus/ProjectActionMenu.cs and Commands/HostAgentCommand.cs: opening a project's Claude CLI runs orchestrator start <repo> --account <email> --window (M.ORCH-T4982), so it runs under the engine's TermHost, shows in Helm and opens in its login's own window, and its CLI list reads the engine's clis kind; mindattic host stays the path when the engine isn't installed. Outcome: build passes; live, a CLI opened from the Launcher shows in Helm's sidebar | 7829e9c |
| M.LNCH-T261 | 2026-12-14 | feature | open | In MindAttic.Launcher, Services/ProviderCredentials.cs, ClaudeBillingMode.cs, ClaudeAuthStatus.cs, HostControlPipeServer.cs and ClaudeRestartGate.cs: with the engine installed, a Claude tab's billing environment comes from the engine's ClaudeLaunchEnv (through orchestrator start, M.LNCH-T260) and restart-resume and account moves are the engine's TermRelaunch, so the Launcher keeps its own billing rules and control pipe only for engine-less machines; the engine's AccountRebalancer stops sending to control pipes of tabs the engine started. Outcome: build passes; a billing switch restarts a Launcher-opened CLI through the engine alone | — |
| M.LNCH-T262 | 2026-12-14 | feature | open | In MindAttic.Launcher, Services/SettingsStore.cs, ProjectDiscovery.cs and Menus (Open Project Tab, ProjectSetupMenu): with the engine installed, the project roster (projects, tab colours, aliases, agent providers) is read from and written to the engine's agent-settings.json (Core ProjectRoster, M.ORCH-T3432) instead of the Launcher's own settings.json, so a colour set in Helm or the Launcher shows in both; the Launcher's file stays for engine-less machines. Outcome: build passes; a tab colour changed in the Launcher shows in Helm's Open Project | — |
| M.LNCH-T263 | 2026-12-14 | feature | closed | Opening a project asks UI or raw CLI: UI opens it through the engine (Helm, later), raw CLI runs plain claude in its own Windows Terminal window on the chosen login with no engine, TermHost or ChatHost in between | 3731cd6 |
| M.LNCH-T264 | 2026-12-14 | fix | open | WorkspaceCommitter.SyncTicketsDb still writes and commits MindAttic.Tickets/data/Tickets.sql, which M.TIX-T1041 retired and ignored: it should write TicketsDb.DumpParts() with TicketsDb.WriteDumpFiles and commit the paths that returns, or its sync now fails at git add | — |
| M.LNCH-T265 | 2026-12-14 | feature | closed | Launcher's Open Project menu (Menus/OpenProjectMenu.cs, ProjectActionMenu.cs) starts a CLI through the daemon's engine.cli.start instead of spawning claude itself; checked by build | a54c8bd |
| M.LNCH-T266 | 2026-12-14 | feature | closed | Route the Launcher's remaining TermHost/claude starts through the daemon: WindowsTerminalLauncher.Open's embedded fallback (startInTermHost -> TermHostLauncher.TryStart, now only reached by Run Command tabs; engine.cli.start commandLine fits) and HostAgentCommand's own claude spawn/restart (the 'mindattic host' tab, no longer opened by the menus) | children done |
| M.LNCH-T267 | 2026-12-14 | feature | closed | HostAgentCommand (mindattic host) asks the daemon instead of starting claude itself: its first start, restart-resume (billing switch, login move) and --resume become engine.cli.start (a pane JSON for --resume: Command claude --resume <id>, ConfigDir, DirectClaude, since engine.cli.start has no resume field) and its relocate/restart loop goes, the daemon's TermRelaunch owning restarts; decide what a legacy restored 'Launcher host' pane inside a daemon TermHost does (it is already the daemon's child); daemon unreachable fails naming MindAttic.Orchestrator.Daemon.exe | 355ab7c |
| M.LNCH-T268 | 2026-12-14 | feature | closed | WindowsTerminalLauncher's embedded TermHost fallback (Run Command tabs) asks the daemon: engine.cli.start commandLine instead of TermHostLauncher.TryStart, which is removed | d747ea8 |
| M.LNCH-T269 | 2026-12-14 | chore | open | After M.LNCH-T265/T267/T268 the Launcher no longer calls ProviderCredentials.Apply, ClaudeLogin.Apply, AgentProvisioning.EnsureProvisionedFireAndForget, HostInputPipeServer's server side, or the ClaudeLoginMarker-writing constructor (IsBusy still reads old markers). Remove them once no old Launcher host pane is running. | — |
| M.LNCH-T270 | 2026-12-15 | docs | closed | Launcher comments: Helm is now MindAttic.SideBar (M.ORCH-T5258) | — |
