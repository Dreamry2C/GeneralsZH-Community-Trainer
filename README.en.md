[简体中文](README.md) | **English**

# C&C Generals: Zero Hour — Community Edition Trainer

A lightweight, standalone green memory trainer tailored for **TheSuperHackers Open-Source Community Edition** `generalszh.exe` ([GeneralsGameCode](https://github.com/TheSuperHackers/GeneralsGameCode)), compatible with Zero Hour and community-edition-powered mods.

> [!IMPORTANT]
> - **Target Binary**: Supports **TheSuperHackers `generalszh.exe` only**. Tested and verified (16/16 AOB signatures matched) on [`weekly-2026-12-11`](https://github.com/TheSuperHackers/GeneralsGameCode/releases/tag/weekly-2026-12-11) to [`weekly-2026-12-25`](https://github.com/TheSuperHackers/GeneralsGameCode/releases/tag/weekly-2026-12-25); **other weekly, older, or future builds may not be compatible** due to code or compiler changes (you can verify beforehand with `--self-test`; partial matches highlight yellow and disable only affected features). Original `Generals.exe` / `game.dat` is **not supported** (the status bar turns red with a warning banner if an original binary is detected).
> - **Scope**: **Single-player Campaign / Skirmish only**. Modifying memory in multiplayer will cause CRC desync.

---

## Features

- **Portable Single-File Green Executable**: Built with WinForms (.NET Framework 4.x x86) with zero external runtime dependencies, and **never writes config files or registry keys**.
- **AOB checks** — Click AOB in the footer to inspect or copy all 16 checks. Missing, ambiguous and unexpected matches are highlighted alongside the affected features; partial builds show yellow status and disable only incompatible features.
- **Clean Auto-Restore**: Automatically restores patched instructions and fog-of-war shroud (including opaque campaign shroud and 3D/minimap visibility) when toggled off or exiting.
- **Control availability** — Game actions are dimmed and disabled until the trainer attaches. Global switches and Restore All become available on attachment. Unit and resource controls unlock in a match. Turning off single-key shortcuts also disables their seven buttons.
- **Appearance and sound** — The trainer starts in dark mode. Click the icon to the left of Help to choose Dark, Light or System. Theme, audio cues and shortcut preferences are available even before the game starts.
- **Match dashboard** — The top right shows cash, net power, rank and upgrade points. Negative net power is highlighted in red.
- **Action feedback** — The footer retains the last result until the next action. The help window includes a shortcut reference, the community project link and previews of the three audio cues.

---

## Release Binaries (Current: `v2026-12-25`)

Pre-built release executables are generated in `release/` (published under GitHub Release [`v2026-12-25`](https://github.com/Dreamry2C/GeneralsZH-Community-Trainer/releases/tag/v2026-12-25), tested on `weekly-2026-12-11` to `weekly-2026-12-25`):

| File | Edition | Description |
| --- | --- | --- |
| `绝命时刻社区版修改器.exe` | Simplified Chinese | Chinese UI & status messages |
| `GeneralsZH-Community-Trainer.exe` | English | English UI & status messages |

---

## Hotkeys

> Hotkeys respond when the game window is in the foreground. All actions and toggles can also be clicked directly in the trainer UI.

### Main Hotkeys

| Hotkey | Feature | Notes |
| --- | --- | --- |
| `F1` | Unit Boost | Enables God Mode + Infinite Ammo + 3-Star on next kill for selected units/structures |
| `F2` | Weaken Unit | Sets selected target(s) HP to `1` and removes God Mode |
| `F3` | Fast Build (Toggle) | Buildings finish instantly at full HP (respects `Shift+M` scope) |
| `F4` | Infinite Ammo (Toggle) | Weapons consume no ammo (respects `Shift+M` scope) |
| `F5` | General All-in-One | Grants `+200M Cash` + Locks Infinite Power (`+9999`) + Max General XP + `+25` Upgrade Points |
| `F6` | Reveal Map (Toggle) | Clears shroud anytime in/before match (local view only; restores on disable/exit) |
| `F7` | Reveal Stealth (Toggle) | Shows enemy stealthed units on both 3D map and minimap (local view only; restores on disable/exit) |
| `Shift+F` / `Shift+S` | Fast Produce / Normal | Instant unit production & tech upgrades / Restore normal speed (respects `Shift+M` scope) |
| `Shift+M` | Switch Target Scope | Toggles between **Self** and **All** (incl. AI) for `F3`, `F4`, and Fast Produce |

### Single-Key Shortcuts (Toggle off in the footer while chatting)

| Hotkey | Feature | Category |
| --- | --- | --- |
| `[` | God Mode on selected unit(s) | Unit |
| `\` | Infinite Ammo on selected unit(s) | Unit |
| `P` | 3-Star on next kill for selected unit(s) | Unit |
| `;` | Add `200,000,000` Cash once (unlocked, spends naturally) | Resource |
| `'` | Lock / Unlock Infinite Power (`+9999`) | Resource |
| `,` | Fill General XP (next unit build or kill hits 5-Star) | Rank |
| `.` | Add `25` General Upgrade Points | Rank |

---

## Build from Source

No Visual Studio or external SDK is required — compiles directly using the built-in Windows `.NET Framework 4.x` C# compiler (`csc.exe`):

```bat
:: Build both Chinese and English release binaries into release\
build.bat

:: Build Chinese edition only
build.bat zh

:: Build English edition only
build.bat en
```

### Offline AOB Self-Test

Verify all 16 AOB signatures against a `generalszh.exe` binary without launching the game:

```bat
release\GeneralsZH-Community-Trainer.exe --self-test "C:\path\to\generalszh.exe"
```

Outputs `self_test_result.txt` in the executable directory (`Resolved: 16/16 (IsReady=True)` means all offline checks passed). Check the main window for live attachment status.

---

## Repository Structure

```text
.
├── Program.cs         # Game integration, hotkeys, themes and shared controls (C# 5, LANG_EN)
├── TrainerView.cs     # Main window, dashboard and status bar
├── TrainerGlyph.cs    # Action icons
├── Banner.cs          # Vector header
├── AobDetails.cs      # Compatibility check details
├── HelpDialog.cs      # Guide, shortcuts and audio previews
├── app.ico            # Application icon
├── build.bat          # Dual-edition build script (outputs to release\)
├── README.md          # Chinese README (primary)
├── README.en.md       # English README
├── .gitignore         # Ignores build outputs and release\ binaries
└── release\           # Built ZH & EN release binaries (excluded from Git tracking)
```

---

## Credits

- Reference — **Kayb.S**
- Author — **Mr.chen**

---

## Disclaimer & License

- This project is a third-party open-source utility intended strictly for single-player campaign and offline skirmish use. Do not use it in multiplayer matches; users assume all responsibility for any desyncs, bans, or account risks.
- Runtime memory patching depends on the target game build and environment. Please back up important save files beforehand and comply with local laws as well as the license terms of [TheSuperHackers/GeneralsGameCode](https://github.com/TheSuperHackers/GeneralsGameCode) and related projects.
- Released under the [GNU General Public License v3.0 (GPL-3.0)](LICENSE) (consistent with `TheSuperHackers/GeneralsGameCode`). Any modified versions distributed publicly must also be open-sourced under GPL-3.0. The software is provided **"AS IS"**, without warranty of any kind, express or implied, and the authors accept no liability for any direct or indirect damages arising from its use.
