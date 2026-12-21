Full audit of Stay Awake. First audit 2026-12-04, second audit 2026-12-15, third audit 2026-12-21 (this file is updated in place). Areas: functional bugs, visual bugs and wording, architecture, account and data security.

# Counts

| Severity | Found | Fixed | Open or proposal |
| --- | --- | --- | --- |
| Critical | 0 | 0 | 0 |
| High | 0 | 0 | 0 |
| Medium | 6 | 5 | 1 |
| Low | 9 | 6 | 3 |

# Findings

Details of each finding (what happens, how it is reached, evidence) are in `docs/audit/findings.md`.

| Id | Title | Severity | Evidence | Status | Note |
| --- | --- | --- | --- | --- | --- |
| B-1 | Typing more than 59 in the Minutes field kept only the first digit ("90" ran for 9 minutes) | Medium | CONFIRMED | **FIXED** | 90 now counts as 59, as in a standard Windows number field |
| R-1 | Copies of version 2.2.1 or older cannot update themselves since the repository moved to wim-to | Medium | CONFIRMED in the old code | **OPEN** | Cannot be fixed in a new version: one manual download on each PC that still has 2.2.1 or older |
| S-4 | "Until 3:15 PM" had no date for a set time that ends on another day | Low | CONFIRMED | **FIXED** | The window and the tray text show the date when the end is not today |
| S-5 | After "Restart" the "On for ..." time started again from 0 and the Duration fields showed 1 h 0 min | Low | CONFIRMED | **FIXED** | The start is handed on to the new version |
| U-1 | The tray icon said "idle", "active" and "(unlimited)" where the window says "Off", "On" and "Until stopped" | Low | CONFIRMED | **FIXED** | One set of words |
| S-1 | Update trust is "whoever can publish a release", no code signature; digest comes from the same API answer | Low | SUSPECTED (design limit, documented as unsigned) | **OPEN** | See proposals |
| S-2 | Small time gap between the final hash check and the move into place | Low | CONFIRMED (code), exploitable only if the folder is writable by another account | **OPEN** | Not reachable in the documented install folder |
| S-3 | Install is two renames; if the process is killed between them the app file is missing | Low | SUSPECTED | **OPEN** | The fix (`File.Replace` on a running program) cannot be tried without a Windows PC |
| B-2 | Restarting to update while Off turned keeping awake on by itself when "Start automatically when opened" was on (the same after a set time that ended during the restart) | Medium | CONFIRMED | **FIXED** | |
| B-3 | "Turn off now": pressing Stop within 0.7 seconds after Start still turned the screen off | Low | CONFIRMED | **FIXED** | |
| V-1 | Windows contrast themes were ignored: the window kept its own light or dark colours | Medium | CONFIRMED | **FIXED** | |
| V-2 | A window that grew (Duration row, update notice) could end below the bottom of a small or strongly scaled screen | Medium | CONFIRMED | **FIXED** | |
| V-3 | The keyboard focus ring touched the word "Off" of a switch | Low | CONFIRMED | **FIXED** | |
| G-1 | No way to open the app at Windows sign-in, so "Start automatically when opened" still needed a person to open it | Medium | CONFIRMED | **ADDED** | |
| G-2 | The tray icon only reacted to a double-click; Windows 11 tray icons open with one click | Low | CONFIRMED | **ADDED** | |

# Proposals (the owner decides)

- **Code signing (S-1).** Sign `Stay-Awake.exe` and let the updater check the signature. It removes the SmartScreen warning and makes an update depend on more than the GitHub account. It needs a paid certificate and a secret in the release workflow.
- **Remember the last choices.** The app always opens with "Until stopped" and "Keep screen on". Remembering the last duration and screen choice saves clicks, but it also changes what "Start automatically when opened" does.

# Visual pass

2026-12-21: the window was run on Linux (Mono with Xvfb) and looked at in every state, also with contrast theme colours and on a small screen: V-1, V-2 and V-3 came out of that. 2026-12-15: the window was not run on Linux. The look was checked by reading the drawing code and the tested colour pairs, and with the pictures the Windows runner takes on every build (light and dark: off, on, a set time, the open lists, the update notice, the switch, and now a session carried on after Restart). Nothing to report beyond U-1.

# Verified sound

See `docs/audit/findings.md`, "Verified sound". In short: the download check (HTTPS, fixed repository, SHA-256 before saving and again before installing), the single running copy, the release of the power request on Stop, on the end of a set time, on exit and on a crash, the arguments a restart hands on, the workflows' permissions, and no secrets or personal data anywhere.

# Residual risks

- The exe is not code-signed (S-1, in the README).
- The swap of the files, the download and the controls have no unit tests; the click-through in CI covers the window.
- "Turn off now" on a laptop with Modern Standby on battery was not tried. Windows can end requests to stay awake there (README, "Laptops on battery").

# Gates, baseline and final

| Gate | Baseline (main) | Final (this branch) |
| --- | --- | --- |
| Update logic tests | 26 passed | 26 passed |
| Window logic tests | 184 passed | 229 passed |
| Whole app compiles (C# 5) | yes | yes |
| Build, tests and click-through on Windows | green (CI) | CI on the pull request |
