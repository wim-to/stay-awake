# Stay Awake

A tiny Windows app that keeps your PC awake, for a set time or until you stop it.

## Features

- **Keep awake:** *Until stopped*, or *For a set time* with a number of hours and minutes (up to 999 hours and 59 minutes) and a live countdown. The window and the tray icon say when it ends, with the date when that is not today.
- **Screen:**
  - *Keep screen on* (default): both the PC and the screen stay on
  - *Turn off after normal time-out*: the screen follows your Windows power settings, the PC stays awake
  - *Turn off now*: the screen turns off right after you press Start, the PC stays awake
- **Start automatically when opened:** switch it on and the app starts keeping awake as soon as you open it, with the default options (until stopped, screen on). The choice is remembered (in `HKEY_CURRENT_USER\Software\Stay Awake`).
- **Open when you sign in:** switch it on and Windows opens the app when you sign in, with only its tray icon. Together with *Start automatically when opened* the PC then stays awake from the moment you sign in. It is a normal startup app: you can also turn it off in Windows Settings (Apps > Startup) or in Task Manager, and the switch shows that. Turn it off before you delete the app.
- Tray icon (grey = off, green = on): a click opens the window, a right-click offers Show window / Start / Stop / Exit. Pointing at it says "off", "on until stopped" or "on until" and the end.
- **Runs once:** opening Stay Awake while it is already running shows the window of the running one instead of starting a second one with a second tray icon.
- Your power settings aren't changed. The app only asks Windows to stay awake while it's active, and that ends when you stop it or exit.
- **Updates itself**, like the other Windows apps (Planner, Time Tracker): 30 seconds after it starts and every 6 hours it checks the [latest release](https://github.com/wim-to/stay-awake/releases/latest). A newer version is downloaded in the background, and the window and the tray menu offer **Restart**. Restarting while the app keeps the PC awake carries on where it was: the same end time, the same screen choice, the same set time in the Duration fields and the same "On for" time. Restarting while it is off leaves it off, also with *Start automatically when opened* on, and restarting from the tray stays in the tray. The new version waits up to 10 seconds for the old one to close, so the two never run side by side. If you don't restart, the update is installed when you exit. When the app is in a folder it can't write to, nothing is downloaded: the window and the tray menu say the version is available and offer **Download**, which opens the release page.

## Limits set by Windows

- **Laptops on battery:** on laptops with Modern Standby, Windows itself ends an app's request to stay awake 5 minutes after the sleep time-out when the laptop runs on battery ([Microsoft's documentation](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-powersetrequest)). Plug it in, or set a longer sleep time-out for battery in Windows Settings.
- Closing the lid, pressing the power button or choosing Sleep still puts the PC to sleep. When it wakes up and the app is still on, it asks Windows to stay awake again.

## Install

Download `Stay-Awake.exe` from the [latest release](https://github.com/wim-to/stay-awake/releases/latest) and put it in a folder of your own, for example `%LOCALAPPDATA%\Programs\Stay Awake`. The app updates by replacing its own file, so it needs a folder you can write to (not `Program Files`; there it only tells you about a new version and opens the release page). Choose a folder that only you can write to, not one shared with other people on the PC: whoever can change the file can change what runs when you open it. Windows SmartScreen may warn because the program isn't code-signed: choose **More info › Run anyway**.

## Privacy

The app sends nothing about you. Its only network traffic is the update check: it asks GitHub (api.github.com) for the latest release and downloads it from github.com, which passes the download on to GitHub's file servers (a `githubusercontent.com` address). GitHub sees what any download sends (such as your IP address), under [GitHub's privacy statement](https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement). The download is only installed when its SHA-256 checksum matches the one GitHub lists for the release. The checksum is checked when the file is downloaded and once more right before it is installed. A release file of more than 20 MB is not downloaded (the app is about 0.1 MB).

## Design

The window looks like a page of Windows 11 Settings (Fluent 2). These are this app's own choices:

- **Status card** at the top: the state in large text ("Off", "On for 0:42:10", "0:59:58 left"), what it means under it, and the Start or Stop button at the right. Start is the one button in the Windows accent colour; Stop and Restart are neutral buttons.
- **Setting cards:** one card per option (64 px high, 6 px corners, 4 px apart) with an icon, a title and its control at the right. The Duration row only shows while *For a set time* is chosen, and the window grows to fit it.
- **Dropdowns** for "Keep awake" and "Screen": a field with the current choice and a chevron that opens a list in which the current choice is marked. Keyboard: Tab to reach it, Space, Enter, F4 or Alt+Down to open, Up and Down to change the choice.
- **Switches** with "On" or "Off" in words for "Open when you sign in" and "Start automatically when opened". A click with the left mouse button or Space toggles it.
- **Message bar** (green) when there is a new version: "Version 1.5.0 is ready to install." with a Restart button, or "Version 1.5.0 is available." with a Download button when it could not be saved next to the app.
- **Version** as a small caption at the bottom left.
- **Icons** are glyphs from the Windows icon font: Segoe Fluent Icons on Windows 11, with Segoe MDL2 Assets as the fallback on Windows 10 (the same code points).
- **Contrast themes** (Windows Settings > Accessibility): the window and the menus use only the colours of the theme.
- **Small screens:** when the window would be higher than the screen, the setting cards are 48 px high instead of 64, and a window that grows past the bottom of the screen moves up.
- Light or dark and the accent colour follow Windows. Text is never smaller than 12 px and has a contrast of at least 4.5:1 in both themes; an accent colour that would be hard to read on is darkened or lightened until it is.
- Options are locked while the app keeps the PC awake; press Stop to change them.

The colours and the texts live in `Logic.cs`, the controls in `Stay Awake.cs`.

## Build

No Visual Studio or SDK needed. Run `build.cmd`, which uses the C# compiler that ships with Windows (.NET Framework 4.x), to produce `Stay Awake.exe`. A local build has version 0.0.0 and never updates itself. `tests\run-tests.cmd` runs the unit tests (the update logic and its file steps, what Windows is asked for, and the window's texts and colours). On GitHub, every build also starts the app in light and dark mode, clicks through it and saves pictures of each step. It checks in Windows' own list (`powercfg /requests`) that the PC and the screen are really kept awake while the app is on and released on Stop, that a set time ends by itself, that closing the window exits while off and keeps running in the tray while on, that starting it a second time leaves one copy running, that a session handed on by "Restart" is carried on, that opening at sign-in works, and that the window follows a contrast theme (`scripts\screenshots.ps1`).

## Making a release

Actions → **Release** → Run workflow on `main` → choose `patch` (fixes), `minor` (new features) or `major` (the first release: 1.0.0). It writes the version into `Version.cs`, builds, runs the unit tests, checks that the program starts, and publishes `Stay-Awake.exe` as a GitHub Release. Installed copies pick it up within 6 hours.

Start it only once **Build** on the newest commit of `main` is green: the release checks that once and stops within a minute (it doesn't wait) while Build is still running or when it failed, because the click-through of the real window only runs in Build.

You can also publish a release yourself on GitHub with a tag like `v1.2.3`: the workflow then builds that version and attaches `Stay-Awake.exe` with its SHA-256. The tag has to point to a commit that is on `main`; any other tag is refused.

The icons (`icon.ico`, `icon-idle.ico`) are generated by `make-icon.ps1`. Rerun it if you change the logo:

```
powershell -ExecutionPolicy Bypass -File make-icon.ps1
```
