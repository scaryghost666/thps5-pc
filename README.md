# THPS5 PC Edition

Play your own copy of *Tony Hawk's Pro Skater 5* (PS4) natively on Windows, with a custom launcher.

**Beta.** This is an unofficial fan project. It is not made or endorsed by Activision, Sony or Tony Hawk.

> **No game files are included.** You need your own decrypted copy of the game. Please don't ask for game files or share them here.

## Download

### [Download THPS5-PC-v1.0.1.zip](https://github.com/scaryghost666/thps5-pc/releases/download/v1.0.1/THPS5-PC-v1.0.1.zip) (73 MB)

Don't use GitHub's green **Code** button to play: that is only the source code.

## What you need

- Windows 11, or Windows 10 version 1903 or later, 64-bit
- A processor with AVX, and 16 GB of memory recommended
- A graphics card with Vulkan 1.3 and a current driver
- The game, `CUSA01412`, with update 1.07. Other regions and versions are not supported yet.
- A controller is recommended

## How to start

1. Extract the whole folder anywhere except Program Files.
2. Put `CUSA01412-app` (the game) and `CUSA01412-patch` (the update) beside it.
3. Open `THPS5 Launcher.exe` and press **PLAY**. The first start can take a few minutes.

Your game folders are only read, never changed. Windows may warn about an unknown publisher, because the launcher is not signed.

## What works

| | |
|---|---|
| Resolution and speed | 1920 × 1080, up to 60 FPS |
| Played so far | The Berrics, Bonfire Beach |
| Tested on | One PC: RTX 3050 Laptop (4 GB), Windows 11 |
| Not working | Online play. Choose **Start private game** for a level. |

AMD and Intel graphics have not been tried. Reports are welcome.

## Reporting a problem

Open an issue with the level, what you were doing, your graphics card and processor, and `user\last_run.log`. The log contains folder names from your PC, so look through it first.

## Credits

Built on [wipeout_pc](https://github.com/AbdelmoumenDeghbouche/wipeout_pc) by AbdelmoumenDeghbouche and contributors, which builds on [bloodborne_pc](https://github.com/deadinside28/bloodborne_pc) by deadinside28 and the graphics code of [shadPS4](https://github.com/shadps4-emu/shadPS4).

## Source and license

GNU GPL, version 2 or later. See [SOURCE.md](SOURCE.md) for what was changed and how to build it.
