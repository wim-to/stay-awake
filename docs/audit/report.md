Full audit of Stay Awake, 2026-12-04. Areas: functional bugs, visual bugs, architecture, account and data security.

# Counts

| Severity | Found | Fixed | Open or proposal |
| --- | --- | --- | --- |
| Critical | 0 | 0 | 0 |
| High | 0 | 0 | 0 |
| Medium | 0 | 0 | 0 |
| Low | 5 | 0 | 5 |

# Findings

Details of each finding (what happens, how it is reached, evidence) are in `docs/audit/findings.md`.

| Id | Title | Severity | Evidence | Status | Note |
| --- | --- | --- | --- | --- | --- |
| S-1 | Update trust is "whoever can publish a release", no code signature; digest comes from the same API answer | Low | SUSPECTED (design limit, documented as unsigned) | **OPEN** | Low: not fixed in this audit |
| S-2 | Small time gap between the final hash check and the move into place | Low | CONFIRMED (code), exploitable only if the folder is writable by another account | **OPEN** | Low: not fixed in this audit |
| S-3 | Install is two renames; if the process is killed between them the app file is missing | Low | SUSPECTED | **OPEN** | Low: not fixed in this audit |
| S-4 | "Until 3:15 PM" has no date for sessions longer than a day (hours go to 999) | Low | CONFIRMED | **OPEN** | Low: not fixed in this audit |
| S-5 | After "Restart to update" the "On for ..." counter starts again from 0 and the hours/minutes boxes are not filled | Low | CONFIRMED | **OPEN** | Low: not fixed in this audit |

# Proposals

None.

# Visual pass

Not done: a Windows tray app with one small settings window, and no screenshot workflow in the repository. The code review of the window found nothing to report.

# Verified sound

- Download verification: HTTPS only for the API call; the asset URL must start with the fixed `https://github.com/wimvdon/stay-awake/releases/download/` (a look-alike host such as `https://github.com.evil/...` fails the prefix; tests cover a foreign host and a case-changed prefix, tests/UpdateLogicTests.cs:77,80); the release page URL is forced to the repo prefix; digest must be `sha256:` plus 64 hex chars; hash compared (case-insensitive hex) before the file is written, and again right before install (Updater.cs:186-198, 261-266). Mismatch deletes the file and logs.
- Which repo: hard-coded `wimvdon/stay-awake`; `git remote` of this checkout is the same repository.
- Downgrade/replay: `IsNewer` compares major.minor.build and ignores 4th part; a tag that is not `vX.Y.Z` with digits only (max 6 each) is ignored (`ParseTag`). `/releases/latest` excludes drafts and pre-releases.
- Builds without a release version (0.0.0) never check; the `--show-update-notice` preview is disabled in releases.
- Resume arguments: digits only, bounded, future end only, screen index range-checked (Logic.cs:104-120); `Process.Start(exePath, arguments)` receives only a fixed switch and numbers built by the app, so no argument injection.
- Single instance: mutex acquired before anything else, before the update leftovers are deleted (Stay Awake.cs:1418-1429); a copy started after "Restart" waits up to 10 s; abandoned mutex (crashed owner) is taken over; a refused mutex lets the app run rather than not start. The registered message cannot trigger anything but "show window".
- Power request release: set only on the UI thread; `StopAwake`, timed expiry (OnTick, Stay Awake.cs:1216-1220) and `OnFormClosed` clear it, and the OS drops a thread's request when the process or thread ends, so a crash or kill does not leave the PC awake. Closing the window while active hides to tray by design; Windows shutdown is not cancelled (`CloseReason` check, 1311-1323).
- Timed sessions use UTC for the end time (no DST problem); the resume end is also UTC ticks.
- Update bytes are held in memory and written only after the hash matches; a failed or offline check deletes the partial `.new` (Updater.cs:200-206, 209-214). A rollback is attempted when the second rename fails.
- Workflows: top-level permissions read-only, write only on the publish job; tag/branch inputs go through `env:`; release refuses non-main, existing tags and "no changes".
- Release page, mutex name and registry key contain no secrets; nothing sensitive is logged (`Trace.WriteLine` only).

# Residual risks

Nothing could be compiled or run here (no .NET on Linux), so the tests in `tests/` ran in CI only. The exe is not code-signed (S-1, in the README).

# Gates, baseline and final

| Gate | Baseline | Final |
| --- | --- | --- |
| Build and tests | green on main (CI) | CI on this pull request |
