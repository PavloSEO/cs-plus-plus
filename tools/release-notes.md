## Install or update

Castle Story++ runs on the Unity 6 port: Castle Story on a current Unity, made from your own Castle Story install the
first time it starts (you must own the game on Steam; nothing of the game is in the package).

- **Launcher (recommended):** download `CastleStoryPlusPlusLauncher.exe` and run it once. It finds Castle Story in your Steam
  libraries, checks the game files, installs the addon, makes a desktop and a Start menu shortcut, and from then on keeps
  the addon updated from these releases. Steam's Play still starts the original game. The exe is not code-signed, so
  Windows SmartScreen may say "Windows protected your PC": choose "More info" > "Run anyway".
- **By hand:** `CastleStoryPlusPlus-<version>-windows.zip`. Unpack it and double-click `Install CastleStoryPlusPlus.bat`.
- `CastleStoryPlusPlus-Essentials-<version>-windows.zip` (only if the release has it): only the bug fixes, performance work and worker AI and pathfinding improvements. Every player of a multiplayer game needs the same edition.

Coming from SpiderHead Addon (the name before 0.3)? The launcher and the installer move your old folder to `CastleStoryPlusPlus-Unity6` and keep your settings and the converted content.

`SHA256SUMS` lists the hash of every file here; the launcher checks the download against it. The first start converts the
game (a minute or so). Saves and settings are shared with the original game.
