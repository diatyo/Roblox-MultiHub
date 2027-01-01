# Roblox MultiHub · Desktop Grid 2×2

This is [diatyo’s fork](https://github.com/diatyo/Roblox-MultiHub) of [Roblox MultiHub 1.4.8](https://github.com/Roblox-MultiHub/Roblox-MultiHub/tree/5a1957772967ce647ad8bdf8206db64473f5b61f). Assign up to four accounts to each Windows virtual desktop, keep their positions across restarts and launch a saved group from one menu.

[![Download the latest RobloxMultiHub.exe for Windows](docs/images/download-windows.svg)](https://github.com/diatyo/Roblox-MultiHub/releases/latest/download/RobloxMultiHub.exe)

Run `RobloxMultiHub.exe` directly on Windows. No installer or build is required. This fork’s EXE is unsigned. See the [latest release](https://github.com/diatyo/Roblox-MultiHub/releases/latest) for release notes and the SHA-256 checksum.

[Download this fork’s source ZIP](https://github.com/diatyo/Roblox-MultiHub/archive/refs/heads/main.zip) · [Build on Windows](#build-on-windows) · [Run tests](#run-tests)

> **Account risk**
> Roblox restricts running multiple game clients on one device and automating gameplay. Review [Roblox’s third-party program rules](https://en.help.roblox.com/hc/en-us/articles/56300668614548-Third-Party-Programs-and-Your-Roblox-Account) before use. Never share session cookies or account files.

## Workspace

![Home showing two desktop groups, account selections and resource usage](docs/images/workspace.png)

Select a desktop on **Home** to review its accounts in **Launch**. You can check the game or server and see which accounts are ready before starting the group.

- **Accounts** shows each account’s desktop and status. Use the checkboxes to select accounts without holding Ctrl. **Ctrl + F** opens search, and **Select all** applies to the filtered list.
- **Layout** separates the desktop overview, display settings and window controls. Select a desktop in **Overview** to edit its slots.
- **Monitor** shows each client’s desktop, CPU and memory usage alongside window controls. Use the sun or moon button in the top bar to switch themes.

[Launch preview](docs/images/launch.png) · [Layout preview](docs/images/layout.png). Screenshots use simulated accounts with automatic placement enabled.

## Virtual desktop groups

1. **Layout → Assign accounts** lets you reserve the four slots before launching. Select a desktop, fill its slots and save. Picking an account assigned elsewhere swaps the positions. Closing a client leaves its slot reserved.
2. **Layout → Overview → Auto-arrange 4 windows per desktop** is off by default. Turn it on to place windows in a 2×2 grid on your selected monitor. MultiHub follows the order in **Win + Tab** and creates missing desktops as needed. It never deletes a desktop.
3. **Launch → Launch by desktop** queues the chosen group in slot order and skips accounts already running in MultiHub. Your manual account selection stays intact.

For example, if the second window on Desktop 1 closes, the top-right slot stays empty. Accounts on Desktop 2 keep their positions. Relaunching that account fills the gap, even if the launch order changes.

**Reset groups** clears reservations and regroups open clients. With auto-arrange on, the grid takes priority over exact positions and minimized states from presets.

### Focus order

With the grid and Anti-AFK enabled, MultiHub checks which desktop actually contains each window. It skips the foreground window, finishes the current desktop first, then visits the other groups in Task View order. It returns to the original window once at the end. Desktop changes remain visible. If Windows cannot provide the desktop list, MultiHub falls back to saved slot order.

### Windows compatibility

Automatic placement and switching use an internal Explorer interface that can change with Windows updates. The supported Windows 11 build numbers are 26100 with revision 2605 or later, 26200 and 26300. You can still assign and launch groups with auto-arrange off.

## Checking for updates

**Upgrading from GUI 1 or 2?** [Download the latest EXE](https://github.com/diatyo/Roblox-MultiHub/releases/latest/download/RobloxMultiHub.exe) once. Those builds check the original project. Finish your Roblox sessions before closing MultiHub and switching to the new EXE.

In the updated EXE, **Settings → Updates** shows the installed version and checks this fork’s [latest release](https://github.com/diatyo/Roblox-MultiHub/releases/latest). Leave the startup check enabled for notifications or use **Check for updates now**. If an update is available, you can open the GitHub release page and download the EXE yourself. MultiHub does not replace files or restart clients during an update check.

## Automatic releases

Each push to `main` starts a [Windows build](https://github.com/diatyo/Roblox-MultiHub/actions/workflows/build.yml), including documentation changes. After the build and all tests pass, GitHub publishes the EXE, its SHA-256 checksum and license notices. The workflow downloads the public files again to verify the checksum.

Tags use the version in `VERSION` and the build run number, for example `v1.4.8-gui.2`. The [Windows download](https://github.com/diatyo/Roblox-MultiHub/releases/latest/download/RobloxMultiHub.exe) follows the latest release. Pull requests and manual runs only build and test. Retrying a published run verifies the existing download.

## Build on Windows

1. Extract the [source ZIP](https://github.com/diatyo/Roblox-MultiHub/archive/refs/heads/main.zip) and open the folder containing `Build.bat`.
2. Run `Build.bat` to compile with the Windows .NET Framework C# compiler.
3. Run the resulting `RobloxMultiHub.exe` in the same folder. The title bar includes **Desktop Grid 2x2**.

This fork shares the original app’s local profile. Closing MultiHub also closes running Roblox clients. Finish your session before switching versions.

The inherited `download/RobloxMultiHub.zip` contains the original project. For this fork’s desktop features, [download the latest Windows EXE](https://github.com/diatyo/Roblox-MultiHub/releases/latest/download/RobloxMultiHub.exe) or build from source.

## Run tests

Run these commands from the repository root in PowerShell. Run the build first so the updater test can read the EXE. These tests use simulated data and require no Roblox account.

```powershell
.\tests\RunGridTests.bat
.\tests\RunFocusTests.bat
.\tests\RunUpdaterTests.bat
```

The grid tests cover reserved positions, account changes, launch queues and window placement. The focus tests use simulated windows and virtual desktops to check visit order, minimized windows, interrupted passes and focus restoration. The updater tests check the compiled EXE against sample release data.

## ✨ Features

**👥 Accounts**
- Log in with a browser, add several with `username:password`, or paste / import / drag-drop cookies (bulk)
- Groups, aliases, notes, saved passwords, profile pictures
- A game per account, search, sorting, your own order
- Edit many accounts at once, view details of many at once (age, Robux, Premium)
- Live status: in game / online / offline
- List view and Cards view
- Startup check: tells you which accounts got signed out

**🚀 Launching**
- Join a game, a specific server (Job ID), a private server, or follow a player
- Search a game by name, pick a server by players / ping / FPS, or random
- Delay between accounts, max-windows limit, auto-close previous window
- Server browser: get many accounts into the **same** server
- Auto-relaunch watcher, Launch all / Stop all

**🪟 Multi-instance & window layout**
- Run many Roblox windows at once
- Automatic grid, custom rows/columns, or fixed size
- [Virtual desktop groups](#virtual-desktop-groups) with four saved positions per desktop
- Scale, gaps, margins, borderless, always-on-top, multi-monitor
- Pin a window to an exact spot, rename windows to account names
- Live preview, auto-capture, global hotkeys

**⚡ Performance**
- FPS cap + graphics presets (quality, textures, anti-aliasing, grass, sky, API…)
- CPU priority + minimize all
- RAM cleaner (like Mem Reduct): clean now or auto-clean over a limit

**💾 Presets**
- Save your whole setup — accounts, games, window layout, settings
- One click restores everything, or run it automatically at startup

**🛠️ Extras**
- Anti-AFK with desktop-based focus order
- Macro recorder (record & replay mouse + keyboard, like TinyTask)
- Dark / light theme, start with Windows

## Privacy

MultiHub stores encrypted account files and backups in the local Windows profile. The app contacts Roblox for account and launch operations and GitHub for update checks. Optional Discord integrations can send status information or screenshots to the configured destination. Keep settings, logs and backups out of public issues and commits.

## Credits and license

The original [Roblox MultiHub project](https://github.com/Roblox-MultiHub/Roblox-MultiHub) provides the account manager, launcher and other base features. This fork adds desktop groups, per-group launching and desktop-aware focus handling. It is independent of Roblox Corporation.

The project is distributed under the [GNU GPL v3](LICENSE). Windows desktop interface declarations are adapted from [Markus Scholtes’ VirtualDesktop](https://github.com/MScholtes/VirtualDesktop) under the [MIT license](VirtualDesktop.LICENSE.txt).
