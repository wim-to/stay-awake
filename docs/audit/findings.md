# Findings (stay-awake)

No Critical, High or Medium findings. The updater verifies what it claims to (HTTPS, fixed repository, SHA-256, re-check before install).

| id | area | title | severity | status | where |
|---|---|---|---|---|---|
| S-1 | security | Update trust is "whoever can publish a release", no code signature; digest comes from the same API answer | Low | SUSPECTED (design limit, documented as unsigned) | Updater.cs:72-92, README Privacy |
| S-2 | security | Small time gap between the final hash check and the move into place | Low | CONFIRMED (code), exploitable only if the folder is writable by another account | Updater.cs:254-285 |
| S-3 | functional | Install is two renames; if the process is killed between them the app file is missing | Low | SUSPECTED | Updater.cs:268-269 |
| S-4 | functional | "Until 3:15 PM" has no date for sessions longer than a day (hours go to 999) | Low | CONFIRMED | Logic.cs:66-72, 75-82 |
| S-5 | functional | After "Restart to update" the "On for ..." counter starts again from 0 and the hours/minutes boxes are not filled | Low | CONFIRMED | Stay Awake.cs:1180-1193 |

## S-1 Trust root is the release, not a signature (Low, SUSPECTED)
`ReadRelease` accepts the asset named `Stay-Awake.exe` whose URL is under `https://github.com/wimvdon/stay-awake/releases/download/` and whose `digest` is `sha256:<64 hex>` (Updater.cs:72-92); `Check` downloads it, compares the SHA-256 and writes it next to the app (Updater.cs:184-200). That stops a corrupted or tampered download (CDN, proxy, partial file) and a release of another repository. It does not stop a malicious release published by someone who controls the repo or the owner's GitHub account, because the digest is read from the same release. The exe is not Authenticode-signed (README says so). Also, the `release: published` path of release.yml builds whatever commit a hand-made tag points to and uploads it with `--clobber`, so every installed copy would take it. No immediate hole; this is the usual residual risk of self-update. Fix options: protect the repo (2FA, tag protection, restrict who can publish releases), and later sign the exe and check the signature in `Swap` too.

## S-2 Gap between check and use (Low, CONFIRMED in code)
`Swap` reads `<app>.exe.new`, hashes it (Updater.cs:261) and a few lines later moves it over the app (269). Between the two another process that can write that folder could replace the file. The same applies between the download and a later install on exit. It matters only when the exe sits in a folder writable by a different, less trusted account (a shared folder, a world-writable path) and is run by a more privileged user; for the documented case (`%LOCALAPPDATA%\Programs\Stay Awake`, own account) a same-user attacker can already replace the exe. The app does not run elevated and the installer is per-user. Fix: keep the verified bytes and write them to the final name directly from memory (`File.WriteAllBytes` to a temp name opened with `FileShare.None`, then move), or hold the `.new` file open exclusively from hash check to move.

## S-3 Two renames, no atomic replace (Low, SUSPECTED)
`Swap` renames the running exe to `.old` and then `.new` to the app name (Updater.cs:268-269); on failure of the second it moves `.old` back (272). If the process is terminated between the two (Windows session end during `InstallOnExit` in `OnFormClosed`, power loss) neither step's recovery runs and `Stay Awake.exe` does not exist until the user downloads it again. The window is microseconds to milliseconds, so it is rare. Fix: `File.Replace(newPath, exePath, oldPath)` (one call), or on startup restore `.old` when the app file is missing (not possible from the missing app itself, so the first is better). I could not test whether `File.Replace` works on a running exe.

## S-4 No date in "Until ..." for long sessions (Low, CONFIRMED)
`ActiveDetail` formats the end with `{1:t}` (Logic.cs:71) and `TrayTip` with `ToString("t")` (Logic.cs:78): time of day only. The hours box allows 999 h. A 30-hour session started at 09:00 shows "Until 3:00 PM", which reads as today. Fix: use a short date and time when the end is not today.

## S-5 Restart carries on, but the display resets (Low, CONFIRMED)
`ResumeAwake` sets the end time and calls `BeginAwake`, which sets `startTime = DateTime.UtcNow` (Stay Awake.cs:1191), so an "Until stopped" session shows "On for 0:00:00" again after an update restart, and the Duration boxes keep their defaults (1180-1187). The power request itself is correct. Cosmetic; fix by passing the start ticks in `--resume` or hiding the counter reset.

## Verified sound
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

## Could not check
Compilation and the unit tests (no .NET Framework here); whether `File.Replace` is safe on a running exe; what GitHub's real `releases/latest` JSON and redirect chain look like for this repo; behaviour under Windows logoff timing; the screenshots pipeline.
