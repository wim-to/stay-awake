# Inventory (stay-awake)

## Screens
Single window (status card Start/Stop, update bar, cards: Keep awake, Duration, Screen, Open when you sign in, Start automatically when opened), tray icon with context menu (Show window, Start/Stop, "Restart to update to x"/"Download version x", Exit) and a tooltip ("Stay Awake: off", "on until stopped", "on until" and the end), balloon tips. No web views, no extra windows.

## Command-line switches
| Switch | Where parsed | Guard |
|---|---|---|
| `--restarted` | Logic.cs:165, `InstanceWaitMs` (177) | none needed; only makes a new copy wait up to 10 s for the mutex |
| `--resume <end ticks> <screen> [<start ticks>]` | Logic.cs:129-151 | digits only, 19 and 1 chars, end must be in the future and within 1000 h, screen index in range; the start is optional (versions up to 2.2.2 do not send it) and is dropped unless it is a plain number that is not in the future |
| `--tray` | Logic.cs `StartsInTray` | none needed; opens without the window (Windows does this at sign-in, and a restart from the tray) |
| `--show-update-notice <ver>` | Updater.cs:123-131 | only when the build version is 0.0.0 (local builds) |

## Files and registry
- `<app>.exe.new` / `<app>.exe.old` next to the running exe (Updater.cs:160-161, 254-285). Created and deleted by the updater; deleted at every start.
- `HKCU\Software\Stay Awake\StartOnOpen` (DWORD), read/written by the app (Stay Awake.cs:661-690). Read: `HKCU\...\Themes\Personalize`, `HKCU\...\DWM\AccentColor`.
- `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, value `Stay Awake` (only while "Open when you sign in" is on), and Windows' own on/off for it in `...\Explorer\StartupApproved\Run` (read; removed when the switch is used).
- Embedded icons only; no other data, no logs (Trace.WriteLine only).

## Single-instance / IPC
Named mutex `Local\StayAwake-3c1f6a52-...` (per logon session) and a registered window message `StayAwake.Show-...` broadcast with `HWND_BROADCAST` (Stay Awake.cs:1361-1426). No pipe/socket.

## Power request
`SetThreadExecutionState(Continuous | SystemRequired [| DisplayRequired])` on the UI thread: set in `ApplyExecutionState` (Stay Awake.cs:1218-1223, refreshed every tick), cleared with `Continuous` alone in `StopAwake` (1214) and in `OnFormClosed` (1344). The state belongs to the thread, so process exit or crash drops it.

## Network (only the updater)
| Request | Code | Notes |
|---|---|---|
| GET `https://api.github.com/repos/wim-to/stay-awake/releases/latest` | Updater.cs:292-300 | unauthenticated, User-Agent `StayAwake-updater`, TLS 1.2 enabled |
| GET `browser_download_url` of asset `Stay-Awake.exe` | Updater.cs:192 | must start with `https://github.com/wim-to/stay-awake/releases/download/` (Updater.cs:84); redirects are followed by WebClient; integrity by SHA-256 `digest` from the API answer |
| Open release page in the browser | Updater.cs:286-290 | URL forced to start with the repo's release path |
Check 30 s after start and every 6 h; stops once a newer version is ready.

## Workflows and secrets
- `build.yml` (push main, PRs): contents read only; builds, tests, screenshots, uploads artifacts, prints the screenshot zip as base64 in the log.
- `release.yml`: manual (workflow_dispatch, on main only) or `release: published`; `permissions: contents: read` for the workflow, `contents: write` only on the `publish` job. Credential: `github.token`. Inputs go through `env:` (no shell injection). Actions used: `actions/checkout@v7`, `upload-artifact@v7`, `download-artifact@v8` (tags, not SHAs).
- No other env vars or secrets.

## Added 2026-12-23
- Windows events the app listens to: `SystemEvents.UserPreferenceChanged` (colours), `PowerModeChanged` (on wake the request to stay awake is made again) and `TimeChanged` (the end time is shown in the new time zone). All three are let go when the window closes.
- Update files are handled by `UpdateFiles` (Updater.cs): `SaveVerified`, `Swap`, `CleanUp`. A download is refused before it starts when the listed size is not between 1 byte and 20 MB.
- `[assembly: DefaultDllImportSearchPaths(System32)]`: kernel32, user32 and dwmapi are loaded from the Windows folder only.
- `release.yml`: the plan job may read Actions runs (`actions: read`) to check that Build passed on the commit; a release published by hand must have its tag on main. `build.yml` no longer keeps its token in the checkout.
- Other ways in were looked for and not found: no file open or drop, no links the app answers to, no web view, no pipe or socket.
