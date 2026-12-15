Full audit of Stay Awake. First audit 2026-12-04, second audit 2026-12-15 (this file is updated in place). Areas: functional bugs, visual bugs and wording, architecture, account and data security.

# Counts

| Severity | Found | Fixed | Open or proposal |
| --- | --- | --- | --- |
| Critical | 0 | 0 | 0 |
| High | 0 | 0 | 0 |
| Medium | 2 | 1 | 1 |
| Low | 6 | 3 | 3 |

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

# Proposals (the owner decides)

- **Code signing (S-1).** Sign `Stay-Awake.exe` and let the updater check the signature. It removes the SmartScreen warning and makes an update depend on more than the GitHub account. It needs a paid certificate and a secret in the release workflow.

# Visual pass

The window cannot run on Linux. The look was checked by reading the drawing code and the tested colour pairs, and with the pictures the Windows runner takes on every build (light and dark: off, on, a set time, the open lists, the update notice, the switch, and now a session carried on after Restart). Nothing to report beyond U-1.

# Verified sound

See `docs/audit/findings.md`, "Verified sound". In short: the download check (HTTPS, fixed repository, SHA-256 before saving and again before installing), the single running copy, the release of the power request on Stop, on the end of a set time, on exit and on a crash, the arguments a restart hands on, the workflows' permissions, and no secrets or personal data anywhere.

# Residual risks

- The exe is not code-signed (S-1, in the README).
- The swap of the files, the download and the controls have no unit tests; the click-through in CI covers the window.
- "Turn off now" on a laptop with Modern Standby on battery was not tried.

# Gates, baseline and final

| Gate | Baseline (main) | Final (this branch) |
| --- | --- | --- |
| Update logic tests | 26 passed | 26 passed |
| Window logic tests | 154 passed | 184 passed |
| Whole app compiles (C# 5) | yes | yes |
| Build, tests and click-through on Windows | green (CI) | CI on the pull request |
