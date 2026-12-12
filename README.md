<p align="center"><img src="CastleStoryPlus/Assets/logo.png" alt="Castle Story++" width="480"></p>

<p align="center">
  <a href="https://github.com/PavloSEO/CastleStoryPlusPlus/releases"><img alt="Release" src="https://img.shields.io/github/v/release/PavloSEO/CastleStoryPlusPlus?include_prereleases&label=release&color=f2b705"></a>
  <a href="LICENSE"><img alt="License: GPL-3.0" src="https://img.shields.io/badge/license-GPL--3.0-1b2430"></a>
  <img alt="Windows" src="https://img.shields.io/badge/platform-Windows-1b2430">
  <img alt="Unity 6" src="https://img.shields.io/badge/Unity-6-1b2430">
</p>

<p align="center">
  <a href="https://github.com/PavloSEO/CastleStoryPlusPlus/releases"><b>Download the launcher</b></a> ·
  <a href="docs/Installation.md">Install</a> ·
  <a href="docs/Features.md">Features</a> ·
  <a href="https://github.com/PavloSEO/CastleStoryPlusPlus/issues">Report a bug</a>
</p>

**Castle Story++** is a community addon for [Castle Story](https://store.steampowered.com/app/227860/Castle_Story/)
on a current Unity (the Unity 6 port). It is a fork of [Castle Story Plus](https://github.com/Tricky12321/CastleStoryPlus)
by Tricky12321 (GPL-3.0): every Castle Story Plus feature, plus its own work on co-op, workers and the way you install
and update it.

<p align="center"><img src="docs/gallery/launcher-update.png" alt="Castle Story++ Launcher: an update is ready, with the release notes" width="760"></p>

## Get it in three steps

1. Download **`CastleStoryPlusPlusLauncher.exe`** from the [releases page](https://github.com/PavloSEO/CastleStoryPlusPlus/releases).
2. Run it. It finds Castle Story in your Steam libraries, checks the game files, installs Castle Story++ and makes a
   desktop shortcut. You need to own the game: nothing of it is in the download, the addon is made from your own copy.
3. Press **PLAY**. From then on the launcher checks the releases, shows what's new and updates the addon for you.

Steam's **Play** still starts the original game; Castle Story++ lives in its own folder (any drive) with its own
shortcut. The launcher is not code-signed yet, so SmartScreen may say "Windows protected your PC": choose
"More info" > "Run anyway". Every release lists the SHA-256 of each file in `SHA256SUMS`.

## What Castle Story++ adds

- **Co-op horde for 2–4 players:** each player their own colour, crystals placed together, shared stockpiles and
  weapon racks between allies, waves that go for any player's crystal, and enemies that grow stronger with the
  number of players.
- **Game settings in the game's own lists:** population cap, crystals together, separate colours, shared storage,
  horde strength. Grouped as "Game" and "Enemies", shown only where they do something, saved with the world, decided
  by the host.
- **Multiplayer you can rely on:** heartbeat ("has not answered for 9 s"), shared pause (`/pause`), host kick
  (`/kick NAME`), lobby teams (`/teams`, `/team N`), match statistics (`/stats`), and desync protection.
- **Furnace fuel choice:** Auto, Coal only or Crystal only, per furnace.
- **Logs for every session:** `BepInEx/logs/<date_time>/`, the newest 30 kept, so a crash can be traced.
- **A launcher:** install once, updates itself and the addon from GitHub releases, shows the release notes.

What's next is in the [issues](https://github.com/PavloSEO/CastleStoryPlusPlus/issues): smarter workers, 5–8 player
co-op, a temple and houses, stockpile sorting. Bug reports with the session's log folder attached help most.

## Building

Windows, no Unity editor needed: `tools/build-windows.ps1` builds the plugin, `dotnet test` runs the unit tests,
`tools/package-windows.ps1` makes the package and `tools/release.sh` publishes a release. See
[Development](docs/Development.md).

Everything below is the Castle Story Plus documentation this fork is based on.

---

**Castle Story Plus** is a quality-of-life and gameplay mod for [Castle Story](https://store.steampowered.com/app/227860/Castle_Story/). It makes workers smarter, gives you more control over your army, adds new buildings, blocks, resources and research, and smooths out map loading and the UI. It is a [BepInEx 5](https://github.com/BepInEx/BepInEx) plugin that uses [HarmonyX](https://github.com/BepInEx/HarmonyX) to patch the game in memory at runtime, and every feature can be switched off on its own.

- **No game files are changed.** To uninstall, delete the plugin folder.
- **No game code is in this repository.** It contains only the mod's own code. Castle Story is © Sauropod Studio.
- **Saves stay compatible.** Saves made with the mod can still be loaded by the unmodded game.


## Highlights

- **Smarter workers:** they find work on their own, reserve tasks and resources, skip unreachable jobs and dig themselves out of holes.
- **Task control:** pause tasks, limit crew size, give a blueprint top priority, or send selected bricktrons straight to a task.
- **Mining and metallurgy:** coal, steel, mine shafts, ore mines and per-resource quarry limits.
- **New buildings and blocks:** warehouse, large and mixed stockpiles, market hall, smithy, armoury, research station, long bricks, wooden slabs and ladders.
- **Building tools:** copy and paste, move buildings, eyedropper and a single build task per team.
- **Research and upgrades:** weapon, armour and colony upgrades in iron, steel and crystal tiers.
- **Army:** call to arms with rally points, smarter archers, retreating and healing fighters, critical hits and a new healing enemy.
- **Experience:** separate work and combat XP with levels, and giant bricktrons.
- **UI:** resource list, terrain minimap with zoom, world search, wave warnings and C# game menus.
- **Saving and performance:** autosave, non-freezing saves, faster loading, more frames per second and fixes for the game's memory leaks.
- **Every feature can be switched off** in the config file or the in-game settings.

## Help wanted: sound design

The treasure guardians (Spirestalker, Cindermane, Boulderback and Ironhorn) have no sounds yet. The mod can already play them (idle calls, roars, footsteps, attacks, hits and deaths, in 3D and at the game's volume); what is missing is someone with sound design skills to make them. If that is you, see [Guardians: sounds](docs/Guardians.md#sounds) for what is needed and open an [issue](https://github.com/PavloSEO/CastleStoryPlusPlus/issues) or a pull request.

## Install

Castle Story++ runs on the Unity 6 port: Castle Story on a current Unity, made from your own Castle Story install the first time it starts (you must own the game on Steam; nothing of the game is in the packages). Download `CastleStoryPlusPlusLauncher.exe` from the [releases page](https://github.com/PavloSEO/CastleStoryPlusPlus/releases) and run it once: it finds Castle Story in Steam, installs the addon and keeps it updated (see [Installation](docs/Installation.md)). Or take the package `CastleStoryPlusPlus-<version>-windows.zip`, unpack it and double-click `Install CastleStoryPlusPlus.bat`. Steam's Play still starts the original game.

> The launcher is not code-signed, so Windows SmartScreen may show "Windows protected your PC" the first time you run it: choose "More info", then "Run anyway". Every release lists the SHA-256 of each file in `SHA256SUMS`.

Only want the fixes? **Castle Story++ - Essentials** (`CastleStoryPlusPlus-Essentials-<version>-windows.zip`, installed the same way) has only the bug fixes, performance work and worker AI and pathfinding improvements: no new buildings, blocks, resources, units or balance changes. See [Editions](docs/Editions.md).

Castle Story++ was called SpiderHead Addon before version 0.3. Run the new installer or launcher over an old install: it moves the `SpiderHeadAddon-Unity6` folder to `CastleStoryPlusPlus-Unity6` with your settings, plugins and converted content, and replaces the old shortcuts.

The installer finds Castle Story in your Steam libraries and puts the port in its folder; Play in Steam then starts the port. Run it again at any time to update; the game also offers updates from the main menu, and Castle Story Plus 0.8.0 and older move over to the port that way. In multiplayer every player needs the same version.

> **Linux launch option:** the game needs the Steam launch option `./run_bepinex.sh %command%`. If Steam is closed while the installer runs, it sets the option itself. Otherwise set it once yourself: right-click Castle Story > Properties > Launch Options.

One-line installers, installer options, updates and manual installation: see [Installation](docs/Installation.md).

## Documentation

| Page | Contents |
|---|---|
| [Features](docs/Features.md) | every feature per area, with its `[Features]` switch |
| [Editions](docs/Editions.md) | Full and Essentials (only the fixes, performance and AI): what is in each, building, saves, multiplayer |
| [Installation](docs/Installation.md) | installers and options, updates, manual installation, why a bootstrap, multiplayer |
| [Configuration](docs/Configuration.md) | the config file, in-game settings and debug mode |
| [Gallery](docs/Gallery.md) | pictures of every building, block, armour stand and stockpile |
| [Contributing](docs/Contributing.md) | reporting bugs, pull requests and the roadmap |
| [Contributors](CONTRIBUTORS.md) | everyone who has contributed |
| [Roadmap](docs/Roadmap.md) | features planned over time: animals (taming, stables, training) and portals |
| [Development](docs/Development.md) | building from source, testing, releasing, project layout, how it works |
| [DevTools](docs/DevTools.md) | the developer plugin, HTTP API, in-game tests and MCP server |
| [Performance](docs/Performance.md) | measuring frame time and memory, what was found and changed |
| [Lua memory leaks](docs/LuaMemoryLeaks.md) | how the leaks of the game's Lua interface were found and fixed |
| [Custom buildings](docs/CustomBuildings.md) | adding a building with its own model and textures |
| [Generated structures](docs/GeneratedStructures.md) | rules for structures the mod builds from blocks: 1x2 bricks in a bond, crust, building order |
| [Guardians](docs/Guardians.md) | rules for the treasure guardians: how they look, model, icon, gait and attack |
| [BepInEx on Mono 2.6](docs/BepInEx-on-Mono-2.6.md) | why and how the bootstrap makes HarmonyX work on the game's runtime |
| [Changelog](CHANGELOG.md) | all changes |

## License

Castle Story Plus is free software under the [GNU General Public License v3](LICENSE) (or any later version): you may
use, copy, change and share it, and whoever shares a changed version must share its full source code under the same
license and keep the copyright notice ([NOTICE](NOTICE)). It covers only the mod's own code, not Castle Story itself,
which belongs to Sauropod Studio; [NOTICE](NOTICE) also allows combining the mod with the game, Unity and BepInEx.

---

Unofficial fan mod, not affiliated with Sauropod Studio. Use it at your own risk and back up your saves.
