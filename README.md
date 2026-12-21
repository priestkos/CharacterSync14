<img src="images/icon.png" width="96">

# CharacterSync14

Every character uses your main character's hotbars, macros, keybinds and settings: when the game opens one of those
save files for any character, it is handed the main character's copy instead.

`/csync` · Dalamud API 15 · .NET 10

> **No support will be provided. This software is to be used as is, without warranty of any kind.**

## Screenshots

Mock-ups built from the window code, not in-game captures.

| | |
| --- | --- |
| ![First use](docs/screenshots/01-first-use.png) | ![Syncing active](docs/screenshots/02-syncing-active.png) |
| **First use** — no main character chosen yet. | **Syncing active** — main character set, one switch per save file. |
| ![Started while logged in](docs/screenshots/03-started-logged-in.png) | ![Stands aside](docs/screenshots/04-stands-aside.png) |
| **Started while logged in** — waits for the next game start and says a restart is required. | **Stands aside** — another copy loaded mid-session, so the redirect stops. |
| ![Backups](docs/screenshots/05-backups.png) | |
| **Backups** — how many to keep, the backups folder and the older backup folders that exist. | |

### Mock-up video

[![Mock-up walkthrough](docs/videos/mockup-walkthrough.gif)](docs/videos/mockup-walkthrough.mp4)

[MP4](docs/videos/mockup-walkthrough.mp4) (~15 s, H.264 1280x720): set the main character, switch a save file off, the
status after the next game start, and the backups row. The gold Mock-up label stays on throughout; this is a mock-up,
not a real in-game capture.

## What it does

- **One main character** — log in on it and press *Set save data to current character*; from then on every login uses
  that character's save data. *Clear main character* undoes it.
- **A switch per save file** — hotbars (`HOTBAR.DAT`), macros (`MACRO.DAT`), keybinds (`KEYBIND.DAT`), chat log
  settings (`LOGFLTR.DAT`), character settings (`COMMON.DAT`), keyboard and gamepad settings (`CONTROL0.DAT`,
  `CONTROL1.DAT`), card sets and Verminion settings (`GS.DAT`) and the HUD layout (`ADDON.DAT`). All on by default;
  *Enable syncing* is the master switch.
- **A backup at each game start** — before the redirect goes in, every character's `.DAT` files (`FFXIV_CHR*/*.DAT`)
  are copied to `pluginConfigs/CharacterSync14/backups/<time>`; *Backups to keep* sets how many (default 7), and old
  ones are pruned only after a new one is complete. If the backup fails, nothing is synced that session, and the next
  start tries again.
- **Only from a clean start** — the redirect is installed only when the plugin starts while no character is logged in
  (normally with the game). Started mid-game, it waits for the next game start, because the logged-in character's
  files are already loaded and would be saved over the main character's.
- **A status line** — whether syncing is active this session, and if not, why. When the hook is in but nothing can be
  redirected yet (*Enable syncing* off, or no main character chosen), it says so instead of "active".

### What it is not meant to do

- **It does not change your save files.** It only changes which folder the game reads them from; each character's own
  files stay where they are.
- **It does not run beside another copy.** While the official Dalamud.CharacterSync plugin, or a KosHome that still has
  its Character Sync app, is loaded, it installs no redirect and says why. If one loads later, the redirect stops
  changing paths for the rest of the session.
- **It does not sync anything it has no switch for.** Any other file in a character's folder is opened as it is.
- **It does not delete the older backups.** Those made by KosHome's app or the official plugin are only opened for
  viewing.

## How it works

The plugin hooks `FileInterface.OpenFile`, resolved by Dalamud's copy of FFXIVClientStructs at game start. For every
file the game opens it checks, cheaply first, whether the path names an `FFXIV_CHR<id>` folder and one of the switched
files; if so, the path is rewritten to the main character's folder and the original function is called with it.
Anything that goes wrong inside the detour opens the file unchanged and is logged. The rewrite, the start-up rules and
the backup rotation are plain C# (`SavePathRedirect.cs`, `SyncRules.cs`, `BackupRotation.cs`) with no game types.

### Moving from KosHome or Dalamud.CharacterSync

Character Sync lived inside KosHome as an app until 2026-12. Settings carry over on first start: until CharacterSync14
has saved its own `pluginConfigs/CharacterSync14/CharacterSync14.json`, it reads KosHome's
`pluginConfigs/KosHome/Dalamud.CharacterSync.json`, or else the official plugin's `pluginConfigs/Dalamud.CharacterSync.json`
(under either namespace it has saved in), without changing either. Only its own types and simple .NET types and
collections are accepted from a settings file; an unreadable own file is kept as `CharacterSync14.json.bad-<time>`.

New backups go to `pluginConfigs/CharacterSync14/backups`. The KosHome app's (`pluginConfigs/KosHome/Dalamud.CharacterSync/backups`)
and the official plugin's (`pluginConfigs/Dalamud.CharacterSync/backups`) stay where they are, each with an *Open*
button while the folder exists.

Update KosHome before using this plugin: an older KosHome does not stop its own Character Sync app for this one, so
while it is loaded CharacterSync14 stands aside (it looks for the app's type in the loaded KosHome assembly) and
`/csync` stays with the app.

## Commands

| Command | Effect |
| --- | --- |
| `/csync` | open or close the settings |

## Settings

- **Enable syncing** — the master switch.
- **Main character** — *Set save data to current character*, *Clear main character*, and which one is set.
- **Backups** — *Backups to keep*, *Open Backups Folder*, and the older backup folders while they exist.
- **One switch per save file** — as listed above.

A game restart is recommended after changing them.

## Build

Requires the .NET 10 SDK and the Dalamud dev distribution
(`%APPDATA%\XIVLauncher\addon\Hooks\dev`, or `DALAMUD_HOME`).

```
dotnet build -c Debug      # load bin/Debug/CharacterSync14.dll as a dev plugin
dotnet build -c Release    # zip in bin/Release/CharacterSync14/latest.zip
```

## Install (dev plugin)

1. `/xlsettings` → Experimental → Dev Plugin Locations → add `bin\Debug\CharacterSync14.dll`.
2. `/xlplugins` → Dev Tools → enable **CharacterSync14**, then restart the game (it syncs only from a clean start).
3. `/csync` opens the settings.

## Tests

A console harness compiles the path rewrite, the start-up rules, the backup rotation, the settings class and
`SettingsJson.cs` with no Dalamud and no game: which paths are rewritten and which are not, every switch against its
`.DAT` name, the start plan for each login state, fail-closed backups, rotation and pruning, the settings import from
KosHome's app and both of the official plugin's namespaces with the type allowlist (and this machine's own files read in
place when they exist), and the other-copy rule.

```
dotnet run --project CharacterSync14.Tests/CharacterSync14.Tests.csproj -c Release    # 153 checks, plus 2 per old settings file on the machine
```

## Limits

- The file hook is not tested in game yet, as a KosHome app or as this plugin.
- The other-copy check for KosHome looks for the app's type in loaded assemblies; a KosHome unloaded moments before
  can still count, which only keeps syncing off until the next game start.

## Credits

Based on [Dalamud.CharacterSync](https://github.com/goaaats/Dalamud.CharacterSync) by goaaats, continued in the forks
[reiichi001](https://github.com/reiichi001/Dalamud.CharacterSync) and
[Xpahtalo](https://github.com/Xpahtalo/Dalamud.CharacterSync) (the active one). The original states no licence. This
code started as a port of a fixed fork of Xpahtalo's `2a9f15e` (2.1.1.2), then was partly rewritten clean-room from a
behaviour spec without reading the original; 24 of 232 code lines matched it when that was measured for KosHome
(settings names and defaults kept so saved settings load, plus a few button labels). Look there when a patch moves `FileInterface.OpenFile` or changes which
`.DAT` files hold what.

## Licence

MIT, see [LICENSE](LICENSE). The original Dalamud.CharacterSync states no licence (see Credits).

The KosLib submodule (the family look) is AGPL-3.0, by the same author.

## Layout

```
CharacterSyncPlugin.cs   entry: /csync, start-up, the OpenFile hook, the other-copy check
Service.cs               Dalamud services
SyncRules.cs             switches per .DAT, start plan, fail-closed backup, other-copy rule
SavePathRedirect.cs      the FFXIV_CHR path rewrite
BackupRotation.cs        backups at game start and pruning
Config/                  saved settings
Interface/ConfigWindow.cs the settings window
SettingsStore.cs         the settings file and the import from KosHome / Dalamud.CharacterSync
SettingsJson.cs          settings JSON and the type allowlist (compiled by the tests)
CharacterSync14.Tests/   console harness
KosLib/                  family look (submodule)
```
