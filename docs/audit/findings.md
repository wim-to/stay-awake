# Findings (stay-awake)

Audits of 2026-12-04, 2026-12-15, 2026-12-21 and 2026-12-23 (the newest is the section "Fourth audit" below the table). Line numbers in the older entries are from the audit that wrote them. No Critical or High findings. The updater verifies what it claims to (HTTPS, fixed repository, SHA-256, re-check before install).

| id | area | title | severity | evidence | status | where |
|---|---|---|---|---|---|---|
| S-1 | security | Update trust is "whoever can publish a release", no code signature; digest comes from the same API answer | Low | SUSPECTED (design limit, documented as unsigned) | OPEN | Updater.cs:72-92, README Privacy |
| S-2 | security | Small time gap between the final hash check and the move into place | Low | CONFIRMED (code), exploitable only if the folder is writable by another account | OPEN | Updater.cs:254-285 |
| S-3 | functional | Install is two renames; if the process is killed between them the app file is missing | Low | SUSPECTED | OPEN | Updater.cs:268-269 |
| S-4 | functional | "Until 3:15 PM" has no date for sessions longer than a day (hours go to 999) | Low | CONFIRMED | FIXED 2026-12-15 | Logic.cs:69-93 |
| S-5 | functional | After "Restart to update" the "On for ..." counter starts again from 0 and the hours/minutes boxes are not filled | Low | CONFIRMED | FIXED 2026-12-15 | Logic.cs:117-161, Stay Awake.cs:1183-1198 |
| B-1 | functional | Typing more than 59 in the Minutes field keeps only the first digit: "90" starts a 9 minute session | Medium | CONFIRMED (failing test first) | FIXED 2026-12-15 | Stay Awake.cs:711-721, Logic.cs:98 |
| U-1 | wording | The tray icon names the same states differently from the window: "idle", "active", "(unlimited)" against "Off", "On", "Until stopped" | Low | CONFIRMED | FIXED 2026-12-15 | Logic.cs:86-93 |
| R-1 | functional | Copies of version 2.2.1 or older cannot update themselves since the repository moved to wim-to: they only accept downloads from the old address | Medium | CONFIRMED in the code of v2.2.1; what GitHub answers at the old address was not seen | OPEN (cannot be fixed in a new version; needs one manual download) | `git show b8f62cc:Updater.cs`, lines 35 and 85 |
| B-2 | functional | Restarting to update while Off turned keeping awake on by itself when "Start automatically when opened" was on (the same after a set time that ended during the restart) | Medium | CONFIRMED (reproduced in the running app, failing test first) | FIXED 2026-12-21 | Logic.cs `StartsWhenOpened` |
| B-3 | functional | "Turn off now": pressing Stop within 0.7 seconds after Start still turned the screen off | Low | CONFIRMED (code) | FIXED 2026-12-21 | Stay Awake.cs `TurnScreenOff` |
| V-1 | accessibility | Windows contrast themes were ignored: the window kept its own light or dark colours | Medium | CONFIRMED | FIXED 2026-12-21 | Logic.cs `Palette.HighContrast` |
| V-2 | visual | A window that grew (Duration row, update notice) could end below the bottom of a small or strongly scaled screen | Medium | CONFIRMED (reproduced on a small screen) | FIXED 2026-12-21 | Logic.cs `CardHeight`, `TopThatFits` |
| V-3 | visual | The keyboard focus ring touched the word "Off" of a switch | Low | CONFIRMED (picture) | FIXED 2026-12-21 | Stay Awake.cs `FluentSwitch` |
| G-1 | missing feature | No way to open the app at Windows sign-in, so "Start automatically when opened" still needed a person to open it | Medium | CONFIRMED | ADDED 2026-12-21 | Stay Awake.cs `SignInStart` |
| G-2 | missing feature | The tray icon only reacted to a double-click; Windows 11 tray icons open with one click | Low | CONFIRMED | ADDED 2026-12-21 | Stay Awake.cs, tray |


## Fourth audit, 2026-12-23

One round with four independent reviewers (bugs, security, looks and wording, structure and tests), each finding checked again against the code. The code was read before the earlier findings. No Critical finding and no confirmed High one. Ids start with `D-` so they do not clash with the earlier rounds.

| id | area | title | severity | evidence | status | where |
|---|---|---|---|---|---|---|
| D-1 | functional | After about 25 days without restarting Windows, a click on "Keep awake" or "Screen" does nothing for the next 25 days | Medium | CONFIRMED (failing test first) | FIXED | Logic.cs `ClosedJustNow`, Stay Awake.cs (FluentDropdown) |
| D-2 | visual | Every 1 px line (cards, buttons, fields, switch) was drawn 2 px wide at half strength; the outline of an Off switch reached 2.2:1 and contrast themes got grey lines | Medium | CONFIRMED (pixels measured in the CI pictures) | FIXED | Stay Awake.cs `Theme.Smooth` |
| D-3 | visual | The words in an open list sat about 5 px above the middle of their row | Medium | CONFIRMED (CI pictures) | FIXED | Stay Awake.cs (FluentMenuRenderer) |
| D-4 | visual | The highlight of a list row was cut off at the right | Low | CONFIRMED (CI pictures) | FIXED | Stay Awake.cs (FluentMenuRenderer) |
| D-5 | visual | "Until 12/24/2026 3:15 PM" could break between the date, the time and "PM" | Low | CONFIRMED | FIXED | Logic.cs `EndText` |
| D-6 | functional | Alt+F4 with a dropdown in focus opened its list where it should close the window | Low | CONFIRMED (click-through step) | FIXED | Stay Awake.cs (FluentDropdown.OnKeyDown) |
| D-7 | accessibility | A screen reader was not told that a dropdown opened or closed | Low | CONFIRMED (code) | FIXED | Stay Awake.cs `NotifyExpanded` |
| D-8 | functional | After the PC was put to sleep by hand and woke up, the request to stay awake may no longer count | High if it happens | SUSPECTED (cannot be tried without a real PC) | FIXED as a precaution | Stay Awake.cs (PowerModeChanged) |
| D-9 | functional | After a change of time zone or clock while the app runs, "Until ..." kept the old zone | Low | CONFIRMED (code) | FIXED | Stay Awake.cs (TimeChanged) |
| D-10 | functional | One failed write of the update turned "Restart to update" into "Download" for good | Low | CONFIRMED (failing test first) | FIXED | Updater.cs `Check`, `UpdateFiles.SaveVerified` |
| D-11 | functional | Digits of other scripts (Arabic-Indic and so on) could be typed in Hours and Minutes | Low | CONFIRMED (failing test first) | FIXED | Logic.cs `IsPlainDigit` |
| D-12 | functional | "Start automatically when opened" could show On while the registry write had failed | Low | CONFIRMED (code) | FIXED | Stay Awake.cs |
| D-13 | security | Windows libraries were looked up along the default search path | Low | CONFIRMED (code) | FIXED | Stay Awake.cs (assembly attribute) |
| D-14 | security | The update download had no size limit | Low | CONFIRMED (failing test first) | FIXED (20 MB) | Updater.cs `SizeAllowed` |
| D-15 | CI | The build left its GitHub token in the checkout's git settings | Low | CONFIRMED (zizmor) | FIXED | build.yml |
| D-16 | CI | A release published by hand was built from whatever commit its tag points to, also one that is not on main | Medium | CONFIRMED (code) | FIXED | release.yml |
| D-17 | CI | The Release workflow could start while the build of that commit was red or still running | Medium | CONFIRMED (code) | FIXED | release.yml |
| D-18 | tests | Nothing checked that Windows is really asked to stay awake, that a set time ends, how the window closes, or the file steps of an update | Medium | CONFIRMED | FIXED | scripts/screenshots.ps1, tests/ |
| D-19 | structure | Unused code (`Theme.Mix`, `Updater.IsReady`) | Low | CONFIRMED | FIXED | Stay Awake.cs, Updater.cs |
| D-20 | visual | The second review found that D-2 made the line under a field and the edge of an On switch half strength | Medium | CONFIRMED (pixels measured in the CI pictures) | FIXED | Stay Awake.cs, check in scripts/screenshots.ps1 |
| O-1 | visual | The window grows 16 px when Start is pressed (the status gets a second line) | Low | CONFIRMED | OPEN (a design choice) | Stay Awake.cs |
| O-2 | visual | With black as Windows accent colour the selection bar in a list has 2.9:1 against the highlight | Low | CONFIRMED (calculated) | OPEN | Logic.cs |
| O-3 | accessibility | A screen reader does not announce "On for ..." or "Off" when the status changes | Low | CONFIRMED (code) | OPEN | Stay Awake.cs |
| O-4 | functional | After the window was once closed to the tray, a polite close request from another program is ignored while on | Low | CONFIRMED (code) | OPEN | Stay Awake.cs (OnFormClosing) |
| O-5 | visual | An open list is a few pixels narrower than its field | Low | CONFIRMED (CI pictures) | OPEN | Stay Awake.cs |
| O-6 | structure | When an update fails, the reason is only written to the debug trace, which nobody sees | Low | CONFIRMED | PROPOSAL | Updater.cs |
| W-1 | CI | GitHub's own actions are pinned by version tag, not by commit | Low | CONFIRMED (zizmor) | WON'T FIX: only first-party actions, and stale pins without Dependabot would break the build for an owner who is not a developer | workflows |
| W-2 | security | TLS version is left to the .NET Framework (1.2 switched on, 1.3 not named) | Low | CONFIRMED (code) | WON'T FIX: naming TLS 1.3 throws on older frameworks; Windows picks the best one | Updater.cs |

Earlier findings looked at again: S-1 (no code signature), S-2 (gap between check and move), S-3 (two renames) and R-1 (copies up to 2.2.1 still look at `wimvdon/stay-awake`) are unchanged and still open. None of them is Critical or High now.

### D-1 in detail
The dropdown remembers when its list closed, so the click that closes the list does not open it again. It compared `Environment.TickCount` values as signed numbers. That counter turns negative after 24.9 days of Windows uptime, and from then on "closed less than 250 ms ago" was true for every click. Now the difference is taken as an unsigned number (`AwakeLogic.ClosedJustNow`), with tests at 25 and 40 days and across the point where the counter starts again. The old expression fails those tests.

### D-2 and D-20 in detail
Lines were drawn at x + 0.5 with smoothing on and GDI+'s default pixel offset, which puts such a line across two pixels at half strength each. `Theme.Smooth` now sets `PixelOffsetMode.Half`, so the line lands on one pixel in its own colour. The click-through counts the rows where the edge of a card is one pixel of exactly the stroke colour (200 rows in light, 276 in dark; it needs 150). The second review then measured that the bottom line of a field (drawn by filling the outline shape inside a clip) and the top and bottom rows of an On switch had become half strength. Those fills now use a shape on whole pixels, and the click-through checks that the line under the number fields has its full colour.

### D-8 in detail
Windows documents the request as lasting until the thread clears it, but several reports say a request made before a sleep the user started no longer holds after waking. This could not be tried: GitHub's Windows machines cannot sleep. On wake the app now clears and makes the request again, which is harmless when it was still in place.

## Verified sound, 2026-12-23
- What Windows is asked for is now checked on Windows itself: `powercfg /requests` lists DISPLAY and SYSTEM while on with "Keep screen on", SYSTEM only with "Turn off after normal time-out", and nothing after Stop, after a set time ends and while Off.
- Closing: X while Off exits, X while on keeps the app in the tray with the request in place, a second start shows the window again, Alt+F4 exits.
- Update file steps (`UpdateFiles`), tried in a temporary folder: a wrong checksum is never saved, a file changed on disk after the check is refused and removed, the swap keeps the old file until the next start, an unwritable folder is reported.
- The size, the address and the checksum of a download are checked before anything is fetched; a release whose asset is over 20 MB is ignored.
- Workflows (zizmor 1.33.1, offline): no injection of untrusted text, no `pull_request_target`, write permission only on the publish job. Left: tag pins (W-1).
- Secrets: a search of the whole git history for key-like strings found nothing. No dependencies, so there is nothing for a dependency scanner to read.
- No account, sign-in, server or sync: two-user tests do not apply. Settings are per Windows user.

## Could not check, 2026-12-23
- gitleaks and Semgrep could not be installed or reach their rules in this session (network policy); the history was searched by hand instead.
- Sleep and wake (D-8), a laptop on battery with Modern Standby, scaling of 150 to 200 % and screens smaller than the runner's, a real update from one release to the next. The window was not run by hand: every picture and check comes from GitHub's Windows machine.

# Earlier audits

## B-1 Minutes above 59 keep the first digit (Medium, CONFIRMED, FIXED)
The Minutes field takes three characters and a range of 0 to 59. The old `TextChanged` handler only took a number inside the range, so while typing "90" the value became 9 at the first key and the second key was ignored. The field still showed 90. Start (in the window or in the tray menu) then ran for 9 minutes, and the field jumped to 9 when it lost the focus. Fixed in `AwakeLogic.TypedNumber` (Logic.cs:98): a number above the range counts as the highest, as a standard Windows number field does, so 90 becomes 59. Text that is not a plain number still changes nothing. Tests: tests/LogicTests.cs, "What is typed in a duration field".

## U-1 Tray words differ from the window (Low, CONFIRMED, FIXED)
The tooltip of the tray icon said "Stay Awake: idle", "Stay Awake: active (unlimited)" and "Stay Awake: active until 3:15 PM", while the window says "Off", "On for ...", "Until stopped" and "Until 3:15 PM" for the same states. The tooltip now says "Stay Awake: off", "Stay Awake: on until stopped" and "Stay Awake: on until 3:15 PM" (Logic.cs:86-93), and the README uses the same words.

## R-1 Older copies cannot follow the move to wim-to (Medium, CONFIRMED in code, OPEN)
Up to v2.2.1 the updater asks `api.github.com/repos/wimvdon/stay-awake/releases/latest` and only accepts a download whose address starts with `https://github.com/wimvdon/stay-awake/releases/download/`. The repository is now `wim-to/stay-awake`: whether GitHub redirects the old address or answers "not found", the download address of every new release starts with `wim-to`, so those copies never see a newer version and say nothing about it. v2.2.2 (2026-12-06) reads the new address. Nothing in a new version can reach the old copies: on each PC that still shows "Version 2.2.1" or lower at the bottom left of the window, download `Stay-Awake.exe` once from the release page and replace the old file. After that updates work again.

## S-1 Trust root is the release, not a signature (Low, SUSPECTED)
`ReadRelease` accepts the asset named `Stay-Awake.exe` whose URL is under `https://github.com/wim-to/stay-awake/releases/download/` and whose `digest` is `sha256:<64 hex>` (Updater.cs:72-92); `Check` downloads it, compares the SHA-256 and writes it next to the app (Updater.cs:184-200). That stops a corrupted or tampered download (CDN, proxy, partial file) and a release of another repository. It does not stop a malicious release published by someone who controls the repo or the owner's GitHub account, because the digest is read from the same release. The exe is not Authenticode-signed (README says so). Also, the `release: published` path of release.yml builds whatever commit a hand-made tag points to and uploads it with `--clobber`, so every installed copy would take it. No immediate hole; this is the usual residual risk of self-update. Fix options: protect the repo (2FA, tag protection, restrict who can publish releases), and later sign the exe and check the signature in `Swap` too.

## S-2 Gap between check and use (Low, CONFIRMED in code)
`Swap` reads `<app>.exe.new`, hashes it (Updater.cs:261) and a few lines later moves it over the app (269). Between the two another process that can write that folder could replace the file. The same applies between the download and a later install on exit. It matters only when the exe sits in a folder writable by a different, less trusted account (a shared folder, a world-writable path) and is run by a more privileged user; for the documented case (`%LOCALAPPDATA%\Programs\Stay Awake`, own account) a same-user attacker can already replace the exe. The app does not run elevated and the installer is per-user. Fix: keep the verified bytes and write them to the final name directly from memory (`File.WriteAllBytes` to a temp name opened with `FileShare.None`, then move), or hold the `.new` file open exclusively from hash check to move.

## S-3 Two renames, no atomic replace (Low, SUSPECTED)
`Swap` renames the running exe to `.old` and then `.new` to the app name (Updater.cs:268-269); on failure of the second it moves `.old` back (272). If the process is terminated between the two (Windows session end during `InstallOnExit` in `OnFormClosed`, power loss) neither step's recovery runs and `Stay Awake.exe` does not exist until the user downloads it again. The window is microseconds to milliseconds, so it is rare. Fix: `File.Replace(newPath, exePath, oldPath)` (one call), or on startup restore `.old` when the app file is missing (not possible from the missing app itself, so the first is better). I could not test whether `File.Replace` works on a running exe.

## S-4 No date in "Until ..." for long sessions (Low, CONFIRMED, FIXED 2026-12-15)
`ActiveDetail` formats the end with `{1:t}` (Logic.cs:71) and `TrayTip` with `ToString("t")` (Logic.cs:78): time of day only. The hours box allows 999 h. A 30-hour session started at 09:00 shows "Until 3:00 PM", which reads as today. Fixed: `AwakeLogic.EndText` (Logic.cs:69) gives the time for an end today and the short date and time for an end on another day; the window and the tray text both use it. Tests in tests/LogicTests.cs ("A set time that ends on another day says which day").

## S-5 Restart carries on, but the display resets (Low, CONFIRMED, FIXED 2026-12-15)
`ResumeAwake` sets the end time and calls `BeginAwake`, which sets `startTime = DateTime.UtcNow` (Stay Awake.cs:1191), so an "Until stopped" session shows "On for 0:00:00" again after an update restart, and the Duration boxes keep their defaults (1180-1187). The power request itself is correct. Fixed: `--resume` now carries the start as an optional third number (Logic.cs:117-151); `ResumeAwake` (Stay Awake.cs:1183) uses it for "On for ..." and fills the Duration fields with the set time (`AwakeLogic.SetTime`). A session handed on by version 2.2.2 or older has no start and is carried on as before. Tests in tests/LogicTests.cs; `scripts/screenshots.ps1` starts the app with such a session and checks the fields.

## Verified sound
- Download verification: HTTPS only for the API call; the asset URL must start with the fixed `https://github.com/wim-to/stay-awake/releases/download/` (a look-alike host such as `https://github.com.evil/...` fails the prefix; tests cover a foreign host and a case-changed prefix, tests/UpdateLogicTests.cs:77,80); the release page URL is forced to the repo prefix; digest must be `sha256:` plus 64 hex chars; hash compared (case-insensitive hex) before the file is written, and again right before install (Updater.cs:186-198, 261-266). Mismatch deletes the file and logs.
- Which repo: hard-coded `wim-to/stay-awake`; `git remote` of this checkout is the same repository.
- Downgrade/replay: `IsNewer` compares major.minor.build and ignores 4th part; a tag that is not `vX.Y.Z` with digits only (max 6 each) is ignored (`ParseTag`). `/releases/latest` excludes drafts and pre-releases.
- Builds without a release version (0.0.0) never check; the `--show-update-notice` preview is disabled in releases.
- Resume arguments: digits only, bounded, future end only, screen index range-checked (Logic.cs:129-151); `Process.Start(exePath, arguments)` receives only a fixed switch and numbers built by the app, so no argument injection.
- Single instance: mutex acquired before anything else, before the update leftovers are deleted (Stay Awake.cs:1431-1442); a copy started after "Restart" waits up to 10 s; abandoned mutex (crashed owner) is taken over; a refused mutex lets the app run rather than not start. The registered message cannot trigger anything but "show window".
- Power request release: set only on the UI thread; `StopAwake`, timed expiry (OnTick, Stay Awake.cs:1228-1232) and `OnFormClosed` clear it, and the OS drops a thread's request when the process or thread ends, so a crash or kill does not leave the PC awake. Closing the window while active hides to tray by design; Windows shutdown is not cancelled (`CloseReason` check, 1324-1336).
- Timed sessions use UTC for the end time (no DST problem); the resume end is also UTC ticks.
- Update bytes are held in memory and written only after the hash matches; a failed or offline check deletes the partial `.new` (Updater.cs:200-206, 209-214). A rollback is attempted when the second rename fails.
- Workflows: top-level permissions read-only, write only on the publish job; tag/branch inputs go through `env:`; release refuses non-main, existing tags and "no changes".
- Release page, mutex name and registry key contain no secrets; nothing sensitive is logged (`Trace.WriteLine` only).

- Added 2026-12-15, checked by reading the code and by the tests: the dropdowns, the switch and the buttons have the same hover, pressed, disabled and keyboard focus states in light and dark; every text and control colour pair is tested at 4.5:1 for five accent colours; the window grows with the status text and with the Duration row; the tray text is cut at the 63 characters Windows allows; the app has one language (English) and American spelling throughout; `--resume` with a start that is missing, in the future or not a number still carries the session on.

- Added 2026-12-21, sync and data: the app has no account, no sign-in and no sync, so nothing can leak or get mixed up between accounts. Everything it keeps is per Windows user (`HKCU`, a mutex per sign-in session), so two people on one PC do not see each other's settings. The only file it writes is the update next to the app, checked against its SHA-256 before it is saved and again before it replaces the app; a half-written download is never installed and is deleted at the next start. The update check sends no version, name or identifier beyond a fixed User-Agent.
- Added 2026-12-21: the startup entry has its path in quotes, holds a fixed switch only, and is written for the current user without administrator rights. What Windows Settings or Task Manager says about it wins.

## Could not check
Whether `File.Replace` is safe on a running exe; what GitHub answers at the old address `wimvdon/stay-awake`; behaviour under Windows logoff timing; whether "Turn off now" keeps a laptop with Modern Standby awake on battery (Windows may end such requests there). The window was not run by hand: the pictures and checks come from the Windows runner in CI.
