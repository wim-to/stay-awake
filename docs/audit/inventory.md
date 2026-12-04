# Inventory (stay-awake)

## Screens
Single window (status card Start/Stop, update bar, cards: Keep awake, Duration, Screen, Start automatically when opened), tray icon with context menu (Open, Start/Stop, "Restart to update"/"Download", Exit), balloon tips. No web views, no extra windows.

## Command-line switches
| Switch | Where parsed | Guard |
|---|---|---|
| `--restarted` | Logic.cs:125, `InstanceWaitMs` (137) | none needed; only makes a new copy wait up to 10 s for the mutex |
| `--resume <ticks> <screen>` | Logic.cs:104-120 | digits only, 19 and 1 chars, end must be in the future and within 1000 h, screen index in range |
| `--show-update-notice <ver>` | Updater.cs:123-131 | only when the build version is 0.0.0 (local builds) |

## Files and registry
- `<app>.exe.new` / `<app>.exe.old` next to the running exe (Updater.cs:160-161, 254-285). Created and deleted by the updater; deleted at every start.
- `HKCU\Software\Stay Awake\StartOnOpen` (DWORD), read/written by the app (Stay Awake.cs:660-689). Read: `HKCU\...\Themes\Personalize`, `HKCU\...\DWM\AccentColor`.
- Embedded icons only; no other data, no logs (Trace.WriteLine only).

## Single-instance / IPC
Named mutex `Local\StayAwake-3c1f6a52-...` (per logon session) and a registered window message `StayAwake.Show-...` broadcast with `HWND_BROADCAST` (Stay Awake.cs:1350-1415). No pipe/socket.

## Power request
`SetThreadExecutionState(Continuous | SystemRequired [| DisplayRequired])` on the UI thread: set in `ApplyExecutionState` (Stay Awake.cs:1206-1211, refreshed every tick), cleared with `Continuous` alone in `StopAwake` (1202) and in `OnFormClosed` (1331). The state belongs to the thread, so process exit or crash drops it.

## Network (only the updater)
| Request | Code | Notes |
|---|---|---|
| GET `https://api.github.com/repos/wimvdon/stay-awake/releases/latest` | Updater.cs:292-300 | unauthenticated, User-Agent `StayAwake-updater`, TLS 1.2 enabled |
| GET `browser_download_url` of asset `Stay-Awake.exe` | Updater.cs:192 | must start with `https://github.com/wimvdon/stay-awake/releases/download/` (Updater.cs:84); redirects are followed by WebClient; integrity by SHA-256 `digest` from the API answer |
| Open release page in the browser | Updater.cs:286-290 | URL forced to start with the repo's release path |
Check 30 s after start and every 6 h; stops once a newer version is ready.

## Workflows and secrets
- `build.yml` (push main, PRs): contents read only; builds, tests, screenshots, uploads artifacts, prints the screenshot zip as base64 in the log.
- `release.yml`: manual (workflow_dispatch, on main only) or `release: published`; `permissions: contents: read` for the workflow, `contents: write` only on the `publish` job. Credential: `github.token`. Inputs go through `env:` (no shell injection). Actions used: `actions/checkout@v4`, `upload-artifact@v4`, `download-artifact@v4` (tags, not SHAs).
- No other env vars or secrets.
