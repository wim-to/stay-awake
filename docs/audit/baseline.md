# Baseline (stay-awake)

## Audit of 2026-12-23

| Gate | Baseline (main, dffca30) | Final (this branch) |
| --- | --- | --- |
| `tests/UpdateLogicTests.cs` | 26 passed, 0 failed | 45 passed, 0 failed |
| `tests/LogicTests.cs` | 231 passed, 0 failed | 250 passed, 0 failed |
| Whole app compiles (C# 5) | yes | yes |
| Build, tests, click-through and pictures on Windows | green on main (CI) | green on the branch (run 51280385369), then again on the pull request |

- Run locally on Linux with Mono (`mcs -langversion:5`), as before. The window itself ran only on GitHub's Windows machine.
- zizmor 1.33.1 ran on the workflows. gitleaks and Semgrep could not be used in this session.

## Audit of 2026-12-21

| Gate | Baseline (main, 5646c09) | Final (this branch) |
| --- | --- | --- |
| `tests/UpdateLogicTests.cs` | 26 passed, 0 failed | 26 passed, 0 failed |
| `tests/LogicTests.cs` | 184 passed, 0 failed | 231 passed, 0 failed |
| Whole app compiles (C# 5) | yes | yes |
| Build, tests, click-through and pictures on Windows | green on main (CI) | CI on the pull request |

- New this time: the window was also run on Linux (Mono 6.8 with Xvfb, the Windows calls replaced by stand-ins), so every state was looked at and changes were compared before and after. Fonts and icons differ from Windows there.

## Audit of 2026-12-15

- CI on `main` (commit 1b80e7f): Build green, Release green (v2.2.2).
- Local, on Linux with Mono 6.8 (the same sources and references as `tests\run-tests.cmd`, compiled with `mcs -langversion:5`):

| Gate | Baseline (main, 1b80e7f) | Final (this branch) |
| --- | --- | --- |
| `tests/UpdateLogicTests.cs` | 26 passed, 0 failed | 26 passed, 0 failed |
| `tests/LogicTests.cs` | 154 passed, 0 failed | 184 passed, 0 failed |
| Whole app compiles (C# 5, 0 warnings) | yes | yes |
| Build, tests, click-through and pictures on Windows | green on main (CI) | CI on the pull request |

- There is no lint or formatter in this repository.
- Not unit tested, as before: the swap of the files, the download, the mutex, the power request and the controls. `scripts/screenshots.ps1` clicks through the window on Windows in CI.

## Audit of 2026-12-04

- CI on `main`: green. Local gates could not run (no C# compiler in that session).
