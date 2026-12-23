# Threat model (stay-awake, 2026-12-23)

## What is worth attacking
- **The program itself.** It runs as the signed-in user and replaces itself with what it downloads. Whoever controls that download runs code on every PC that has the app.
- Nothing else: no account, no personal data, no server, no money. The only stored settings are two switches in the user's own registry.

## Who could attack
| Who | Through | Where it is stopped, or the finding |
| --- | --- | --- |
| Someone on the network path (Wi-Fi, proxy) | the update check and the download | HTTPS, a fixed repository address, SHA-256 before saving and before installing, 20 MB limit (verified sound; D-14) |
| Someone who can publish a release or push to the repository | a release with their own exe | Not stopped by the app: the checksum comes from the same release (S-1, open). Narrowed this round: a hand-published tag must be on main (D-16) and the release needs a green build (D-17) |
| A compromised GitHub action | the build that makes the exe | Only GitHub's own actions are used, pinned by tag (W-1) |
| Another account on the same PC | the app's folder, the `.new` file | Only when the app sits in a folder others can write to (S-2, open; the README says where to put it) |
| Another program of the same user | command-line switches, the "show window" message, the library search path | Switches accept digits only and a bounded end time; the message can only show the window; libraries load from the Windows folder (D-13) |
| A person at the keyboard | the Hours and Minutes fields | Plain digits only, bounded (D-11) |

## Trust boundaries
1. The answer of `api.github.com` and the downloaded file: checked in `UpdateLogic.ReadRelease`, `UpdateFiles.SaveVerified` and `UpdateFiles.Swap`.
2. The command line (`--resume`, `--restarted`, `--tray`): checked in `AwakeLogic`.
3. The registry values the app reads: a missing or odd value falls back to the default.
4. The release workflow's inputs (`bump`, the tag of a hand-published release): passed through `env:`, tag format and place on main checked.
