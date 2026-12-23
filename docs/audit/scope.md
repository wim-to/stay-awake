# Scope (stay-awake, audits of 2026-12-04, 2026-12-15, 2026-12-21 and 2026-12-23)

## In scope
- `Stay Awake.cs` (window, tray, power request, single instance, Main), `Logic.cs`, `Updater.cs`, `Version.cs`, `build.cmd`, `make-icon.ps1`, `scripts/screenshots.ps1`, `tests/`, `.github/workflows/{build,release}.yml`, `README.md`.
- 2026-12-04: source reading only (no C# compiler in that session).
- 2026-12-15: the unit tests were compiled and run on Linux with Mono 6.8 (`mcs -langversion:5`), and the whole app was compiled the same way as a type check. The window itself cannot run on Linux: the build, the click-through and the pictures ran on GitHub's Windows runner (`build.yml`).

- 2026-12-23: the same local checks, and the click-through on GitHub's Windows machine now also reads Windows' own list of requests to stay awake (`powercfg /requests`) on that machine. Nothing outside the repository and its own CI runs was touched.

## Out of scope (not contacted, not exercised)
- `https://api.github.com/repos/wim-to/stay-awake/releases/latest` and `https://github.com/wim-to/stay-awake/releases/...` (what the updater talks to), and the GitHub redirect targets of the download (githubusercontent hosts; not named in the code).
- GitHub Actions runs, the GitHub Releases of the repo, and the owner's GitHub account/`GITHUB_TOKEN` (the only credential the workflows use).
- Windows registry of the owner's PC (`HKCU\Software\Stay Awake`), the installed exe and the real release assets. The list of releases was read through the GitHub API (v1.0.0 to v2.2.2, each with `Stay-Awake.exe` and a `sha256:` digest); nothing was downloaded or changed.
- The old address `wimvdon/stay-awake`: not reachable from this session, so what GitHub answers there (a redirect or "not found") was not seen.
- No Cloudflare, Firebase, API keys or `.env`: none in the repo (`git log --all -p` for key-like strings: nothing).
