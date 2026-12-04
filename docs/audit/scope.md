# Scope (stay-awake, audit 2026-12-04)

## In scope
- `Stay Awake.cs` (window, tray, power request, single instance, Main), `Logic.cs`, `Updater.cs`, `Version.cs`, `build.cmd`, `make-icon.ps1`, `scripts/screenshots.ps1`, `tests/`, `.github/workflows/{build,release}.yml`, `README.md`.
- Source reading only for the C# code: no `dotnet`, `mono`, `mcs` or `csc` exists in this Linux session, so nothing could be compiled and the tests in `tests/` could not be run.

## Out of scope (not contacted, not exercised)
- `https://api.github.com/repos/wimvdon/stay-awake/releases/latest` and `https://github.com/wimvdon/stay-awake/releases/...` (what the updater talks to), and the GitHub redirect targets of the download (githubusercontent hosts; not named in the code).
- GitHub Actions runs, the GitHub Releases of the repo, and the owner's GitHub account/`GITHUB_TOKEN` (the only credential the workflows use).
- Windows registry of the owner's PC (`HKCU\Software\Stay Awake`), the installed exe and the real release assets. I could not check what an actual `releases/latest` answer looks like.
- No Cloudflare, Firebase, API keys or `.env`: none in the repo (`git log --all -p` for key-like strings: nothing).
