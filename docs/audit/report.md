Full audit of Stay Awake, fourth round, 2026-12-23 (earlier rounds: 2026-12-04, 2026-12-15, 2026-12-21; their findings are in `docs/audit/findings.md`). Areas: functional bugs, looks and wording, structure and tests, security, speed. One round, four independent reviewers, every finding checked again, then a second hostile review of the changes.

# Counts (this round)

| Severity | Found | Fixed | Open, proposal or won't fix |
| --- | --- | --- | --- |
| Critical | 0 | 0 | 0 |
| High (suspected, could not be tried) | 1 | 1 | 0 |
| Medium | 7 | 7 | 0 |
| Low | 20 | 12 | 8 |

Still open from earlier rounds: S-1, S-2, S-3 and R-1 (all looked at again, none Critical or High).

# Findings

Details are in `docs/audit/findings.md`, "Fourth audit".

| Id | Title | Severity | Evidence | Status |
| --- | --- | --- | --- | --- |
| D-1 | After about 25 days without restarting Windows, the two dropdowns stop reacting to clicks | Medium | CONFIRMED | **FIXED** |
| D-2 | Every thin line was drawn 2 px wide at half strength | Medium | CONFIRMED | **FIXED** |
| D-3 | Words in an open list sat too high in their row | Medium | CONFIRMED | **FIXED** |
| D-16 | A release published by hand could be built from a commit that is not on main | Medium | CONFIRMED | **FIXED** |
| D-17 | A release could start while the build of that commit was red or still running | Medium | CONFIRMED | **FIXED** |
| D-18 | No check that Windows is really asked to stay awake, that a set time ends, how the window closes, or the file steps of an update | Medium | CONFIRMED | **FIXED** |
| D-20 | Found by the second review: the fix for D-2 made the line under a field and the edge of an On switch faint | Medium | CONFIRMED | **FIXED** |
| D-8 | After a sleep started by hand, the request to stay awake may be gone on wake | High if it happens | SUSPECTED | **FIXED** as a precaution |
| D-4 to D-7, D-9 to D-15, D-19 | Twelve small ones: list highlight cut off, date and time breaking over two lines, Alt+F4 on a dropdown, screen reader not told a list opened, time zone change, a failed write of an update, foreign digits, the start-on-open switch, library search path, download size limit, build token, unused code | Low | CONFIRMED | **FIXED** |
| O-1 to O-5 | Window grows 16 px on Start; black accent bar 2.9:1; status change not announced to a screen reader; polite close request ignored while on after closing to the tray; list a few pixels narrower than its field | Low | CONFIRMED | **OPEN** |
| O-6 | A failed update leaves no trace the owner can read | Low | CONFIRMED | **PROPOSAL** |
| W-1, W-2 | Actions pinned by tag; TLS version left to Windows | Low | CONFIRMED | **WON'T FIX** (reasons in findings.md) |
| S-1 | An update is trusted because it is a release of the repository; the exe has no signature | Low | design limit | **OPEN**, see proposals |
| S-2, S-3 | Gap between the last check and the move; two renames instead of one step | Low | code | **OPEN** |
| R-1 | Copies of 2.2.1 or older cannot update themselves since the move to wim-to | Medium | CONFIRMED in the old code | **OPEN**: one manual download per PC |

# Proposals (the owner decides)

- **Make an update depend on more than the GitHub account (S-1).** Either a code-signing certificate (paid, also removes the SmartScreen warning), or a free signature: the release signs the exe with a private key kept as a repository secret and the app checks it with the public key built in. Until then, the protection is the account: two-step sign-in on both GitHub accounts, a rule that protects `main` and the `v*` tags, and immutable releases switched on.
- **A small log file for failed updates (O-6)**, so "it did not update" can be answered.
- **A check after each release** that the published file's checksum is the one the app will see, and that the previous version accepts it.
- **Announce status changes to screen readers (O-3).**

# Visual pass

Every picture GitHub's Windows machine takes (light and dark: off, on, a set time, both open lists, keyboard focus, the update notice, the switches, a contrast theme, a session carried on, the second start) was looked at and measured before and after. D-2, D-3, D-4 and D-20 came from pixels in those pictures. Not seen: scaling above 100 %, a small screen, the tray menu, the "Download" notice, a contrast theme while on.

# Verified sound

See `docs/audit/findings.md`, "Verified sound, 2026-12-23": what Windows is asked for (now checked in Windows' own list), the ways the window closes, the file steps of an update, the download checks, the workflows, no secrets in the history, no account or sync.

# Residual risks

- The exe is not code-signed (S-1).
- gitleaks and Semgrep could not run in this session; the git history was searched by hand and zizmor ran on the workflows.
- Never tried on a real PC this round: sleep and wake (D-8), a laptop on battery, scaling of 150 to 200 %, a real update from the previous release.
- Settings that live only on GitHub (who may push, tag rules, two-step sign-in) cannot be read from the repository.

# Gates, baseline and final

| Gate | Baseline (main, dffca30) | Final (this branch) |
| --- | --- | --- |
| Update logic tests | 26 passed | 45 passed |
| Window logic tests | 231 passed | 250 passed |
| Whole app compiles (C# 5) | yes | yes |
| Build, tests and click-through on Windows | green | green |
